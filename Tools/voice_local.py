"""Local-only PCM16 voice path for the Prism loopback service."""
import base64
import threading

asr_lock = threading.Lock()
recognizer = None

def recognize(encoded):
    global recognizer
    import numpy as np
    raw = base64.b64decode(encoded, validate=True)
    if not 9600 <= len(raw) <= 672000 or len(raw)%2:
        return dict(error="请录制 1 到 20 秒语音")
    audio = np.frombuffer(raw,dtype="<i2").astype("float32")/32768
    if np.max(np.abs(audio)) < .003:
        return dict(error="音量太低，请靠近麦克风")
    with asr_lock:
        if recognizer is None:
            from faster_whisper import WhisperModel
            recognizer = WhisperModel("small",device="cpu",compute_type="int8",
                                      cpu_threads=4,local_files_only=True)
        parts,_ = recognizer.transcribe(audio, language="zh", beam_size=2,
                                        condition_on_previous_text=False,
                                        vad_filter=True,initial_prompt="以下是普通话简体中文对话。")
        transcript = "".join(s.text for s in parts if s.no_speech_prob<.8).strip()
    if not transcript:
        return dict(error="未识别到语音，请再说一次")
    return dict(transcript=transcript[:500])

speech_lock = threading.Lock()

def speak(text):
    import subprocess
    from pathlib import Path
    with speech_lock:
        proc = subprocess.run(["powershell.exe","-NoProfile","-NonInteractive","-File",
                              str(Path(__file__).with_name("read_aloud.ps1"))],
                              input=base64.b64encode(text.encode())+b"\n",
                              capture_output=True,timeout=30,creationflags=subprocess.CREATE_NO_WINDOW)
    if proc.returncode:
        raise RuntimeError("Windows speech failed")
    return proc.stdout.strip().decode("ascii")
