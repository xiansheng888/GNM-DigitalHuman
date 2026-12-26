"""Prism's local text relay. No audio, images, keys or transcripts in logs."""
import json
import os
import socketserver
import threading
import time
from collections import deque
from urllib.error import HTTPError
from urllib.request import Request, HTTPRedirectHandler, build_opener

PORT = 18642
KEY = os.getenv("DEEPSEEK_API_KEY", "").strip()
MODEL = os.getenv("PRISM_MODEL", "deepseek-flash")
NAMES = ["霜白", "赤铜", "靛蓝"]
STYLES = ["温和细致", "简洁务实", "活泼有创意"]
budget = deque()
lock = threading.Lock()

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None

def narration(text):
    from voice_local import speak
    if not isinstance(text,str) or not 0 < len(text) <= 320:
        raise ValueError
    try:
        audio = speak(text)
        if not audio:
            raise ValueError
        return dict(audio=audio,rate=16000)
    except Exception:
        return dict(error="系统语音不可用，请检查电脑中文语音包")

def complete(data):
    avatar = data["avatar"]
    items = data["turns"]
    if avatar not in range(3) or not isinstance(items, list) or len(items) not in range(1, 14, 2):
        raise ValueError
    prompt = (f"你是棱镜工作室的数字人助手{NAMES[avatar]}，说话{STYLES[avatar]}。"
              "使用用户的语言，默认中文。直接回答，通常不超过120字，用纯文本。"
              "你仅收到文字，不要声称能看到、听到用户或执行外部操作。")
    messages = [dict(role="system", content=prompt)]
    for i, item in enumerate(items):
        if not isinstance(item, str) or not 0 < len(item.strip()) <= (1200 if i % 2 else 500):
            raise ValueError
        messages.append(dict(role="assistant" if i % 2 else "user", content=item))
    if not KEY:
        return dict(error="电脑端未配置 DeepSeek 密钥")
    with lock:
        now = time.monotonic()
        while budget and now-budget[0] > 60:
            budget.popleft()
        if len(budget) >= 12:
            return dict(error="发送太快，请稍后重试")
        budget.append(now)
    payload = dict(model=MODEL, messages=messages, max_tokens=480, thinking={"type":"disabled"})
    req = Request("https://api.deepseek.com/chat/completions", json.dumps(payload).encode(),
                  {"Authorization":"Bearer "+KEY, "Content-Type":"application/json"})
    with build_opener(NoRedirect).open(req, timeout=35) as response:
        choice = json.load(response)["choices"][0]
    answer = choice["message"]["content"].strip()
    if not answer:
        return dict(error="没有收到正文，请重试")
    if choice.get("finish_reason") == "length" or len(answer)>1200:
        answer = answer[:1180]+"…（可发送“继续”）"
    result = dict(reply=answer)
    if data.get("read"):
        result.update(narration(answer[:320]))
    return result

class Handler(socketserver.StreamRequestHandler):
    timeout = 5

    def handle(self):
        try:
            line = self.rfile.readline(910000)
            if not line.endswith(b"\n"):
                return
            data = json.loads(line)
            if "narrate" in data:
                result = narration(data["narrate"])
            elif "audio" in data:
                try:
                    from voice_local import recognize
                    result = recognize(data["audio"])
                except Exception:
                    result = dict(error="识别失败，请检查电脑离线语音模型")
            else:
                result = complete(data)
        except HTTPError as exc:
            msg = {401:"密钥无效",402:"余额不足",429:"请求频繁",400:"请检查模型配置"}
            result = dict(error="DeepSeek "+msg.get(exc.code, "服务暂不可用")+" "+str(exc.code))
        except OSError:
            result = dict(error="电脑无法连接 DeepSeek，请检查网络")
        except Exception:
            result = dict(error="消息格式或模型响应异常")
        try:
            self.wfile.write(json.dumps(result).encode()+b"\n")
        except OSError:
            pass

if __name__ == "__main__":
    if not KEY:
        print("未配置 DEEPSEEK_API_KEY，仍可使用本地朗读")
    with socketserver.ThreadingTCPServer(("127.0.0.1",PORT),Handler) as relay:
        print(f"Prism / {MODEL} / 127.0.0.1:{PORT} / Ctrl+C 结束",flush=True)
        try:
            relay.serve_forever()
        except KeyboardInterrupt:
            pass




