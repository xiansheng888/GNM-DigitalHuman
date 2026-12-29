"""Bounded JSON ingress and a single private FunASR worker."""
import asyncio
import base64
import json
import os
from pathlib import Path
import subprocess
import time

from fastapi import HTTPException, Request
from hotwords import PROFILES
from speech_terms import plan, lazy_pinyin
import speech_semantics

HERE = Path(__file__).resolve().parent
ENV = HERE.parent / 'KnowledgeData' / 'asr' / '.venv'
PYTHON = ENV / ('Scripts/python.exe' if os.name == 'nt' else 'bin/python')
MAX_PCM = 21 * 32000
MAX_BODY = MAX_PCM * 4 // 3 + 1024


async def read_audio(request: Request):
    # Bound chunked bodies too. No multipart parser or spooled temporary files.
    body = bytearray()
    async for chunk in request.stream():
        if len(body) + len(chunk) > MAX_BODY:
            raise HTTPException(413, '录音不能超过 21 秒')
        body.extend(chunk)
    try:
        obj = json.loads(body.decode('utf-8'))
        if not isinstance(obj, dict) or obj.keys() - {'audio', 'base'} or not isinstance(obj.get('audio'), str):
            raise ValueError
        if 'base' in obj and obj['base'] not in PROFILES:
            raise HTTPException(400, 'base 只支持 school、game 或 career')
        pcm = base64.b64decode(obj['audio'], validate=True)
    except (ValueError, RecursionError):
        raise HTTPException(400, '请提供 JSON 格式的 Base64 audio 字段') from None
    if len(pcm) > MAX_PCM:
        raise HTTPException(413, '录音不能超过 21 秒')
    if len(pcm) < 9600 or len(pcm) % 2 or pcm.startswith((b'RIFF', b'OggS', b'fLaC', b'ID3')):
        raise HTTPException(400, '请提供至少 0.3 秒的 16 kHz 单声道 PCM16LE 裸音频')
    return pcm, obj.get('base')


def exchange(process, pcm=None, base=None, hints=(), retry=False):
    if pcm is not None:
        process.stdin.write(json.dumps([len(pcm), base, hints, retry]).encode('ascii') + b'\n')
        process.stdin.write(pcm)
        process.stdin.flush()
    return json.loads(process.stdout.readline(65536))


class SpeechService:
    def __init__(self, library):
        self.library = library
        self.process = None
        self.lock = asyncio.Lock()
        self.loaded = False
        self.last_semantic = 'none'

    def dictionary_status(self):
        return dict(pinyin=lazy_pinyin is not None, semantic_enabled=speech_semantics.ENABLED,
                    last_semantic=self.last_semantic,
                    auto_terms={k: len(v) for k, v in self.library.speech_terms.items()})

    @property
    def ready(self):
        return self.loaded and self.process is not None and self.process.poll() is None

    async def warm_up(self):
        async with self.lock:
            await self.start()
            print('FunASR 已就绪' if self.ready else 'FunASR 未就绪，文字服务仍可用', flush=True)

    def stop(self):
        self.loaded = False
        process, self.process = self.process, None
        if process is not None:
            if process.poll() is None:
                process.kill()
            process.wait()
            process.stdin.close()
            process.stdout.close()

    async def start(self):
        self.stop()
        if not PYTHON.is_file():
            return
        try:
            env = {k: v for k, v in os.environ.items()
                   if k.upper() in ('PATH', 'SYSTEMROOT', 'TEMP', 'TMP', 'USERPROFILE',
                                    'APPDATA', 'LOCALAPPDATA', 'SYSTEMDRIVE', 'WINDIR')}
            self.process = subprocess.Popen(
                [str(PYTHON), '-E', '-B', '-u', '-X', 'utf8', str(HERE / 'asr_worker.py')],
                stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0), env=env)
            result = await asyncio.wait_for(asyncio.to_thread(exchange, self.process), 60)
            self.loaded = isinstance(result, dict) and result.get('ready') is True
        except (OSError, ValueError, TimeoutError):
            self.stop()

    async def refine(self, result, pcm, base, words, deadline):
        first = result['transcript']
        remaining = deadline - time.monotonic()
        if not words or not first or remaining < .35:
            return
        try:
            revision = await asyncio.wait_for(
                asyncio.to_thread(plan, self.library, base, first, words), min(.6, remaining))
        except Exception:
            # Retrieval is optional. Never include user text or exception locals in the logs.
            print('语音纠错检索不可用，已保留首轮结果', flush=True)
            return
        if not revision:
            return
        remaining = deadline - time.monotonic()
        if remaining < max(.35, result['processing_ms'] * .0015):
            return
        try:
            other = await asyncio.wait_for(
                asyncio.to_thread(exchange, self.process, pcm, base, revision.hints, True), remaining)
        except (OSError, ValueError, TimeoutError):
            # A late reply must not become the first result of the next request.
            self.stop()
            return
        if other.get('base') != base or not other.get('transcript'):
            return
        result.update(passes=2, dynamic_hint_count=other['hint_count'])
        if other['hint_count'] and self.library.speech_terms.get(base) is words:
            revised = revision.apply(first, other['transcript'])
            result.update(transcript=revised, corrected=revised != first)

    async def recognize(self, request: Request):
        started = time.monotonic()
        if self.lock.locked():
            raise HTTPException(429, '语音识别忙，请稍后重试')
        async with self.lock:
            try:
                pcm, base = await asyncio.wait_for(read_audio(request), 10)
            except TimeoutError:
                raise HTTPException(408, '录音上传超时，请重试') from None
            if not self.ready:
                await self.start()
            if not self.ready:
                raise HTTPException(503, '语音识别未就绪，请检查 FunASR 安装和模型')
            try:
                words = self.library.speech_terms.get(base, ())
                hints = [w for w in words[:100] if len(w) >= 3][:20]
                result = await asyncio.wait_for(asyncio.to_thread(exchange, self.process, pcm, base, hints), 45)
                if 'transcript' not in result or result.get('base') != base:
                    raise HTTPException(503, '语音识别失败，请重试')
                result.update(passes=1, corrected=False, dynamic_hint_count=0)
                # Leave headroom for transport within the Unity client's six-second timeout.
                await self.refine(result, pcm, base, words, started + 4.8)
            except (OSError, ValueError, TimeoutError):
                self.stop()
                raise HTTPException(503, '语音识别进程异常，请重试') from None
            except asyncio.CancelledError:
                self.stop()
                raise
        # Release the local recognizer and drop PCM before waiting on a text-only service.
        del pcm
        result['semantic_status'] = 'skipped'
        if not result['transcript']:
            result['error'] = '未检测到清晰语音，请重新说话'
        elif (not result['corrected'] and base and self.library.speech_terms.get(base) is words
              and not await request.is_disconnected()):
            revised, status = await speech_semantics.review(base, result['transcript'], words, started + 4.8)
            if status in ('corrected', 'kept', 'timeout', 'unavailable', 'invalid'):
                self.last_semantic = status
            if self.library.speech_terms.get(base) is words:
                result['semantic_status'] = status
                if status == 'corrected':
                    result.update(transcript=revised, corrected=True)
            else:
                result['semantic_status'] = 'stale'
        result['processing_ms'] = round((time.monotonic() - started) * 1000)
        return result
