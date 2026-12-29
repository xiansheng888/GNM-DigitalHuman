"""Single-user knowledge service for the local workstation."""
from library import Library, BASES
from answers import KEY, WARNING, ask, chat, retrieve
from speech import SpeechService
from pathlib import Path
from typing import Literal
from contextlib import asynccontextmanager
import asyncio
import re
import sys
import webbrowser
import uvicorn
from fastapi import FastAPI, HTTPException, Request
from fastapi.responses import FileResponse, JSONResponse
from pydantic import BaseModel, ConfigDict, Field, field_validator
from starlette.middleware.trustedhost import TrustedHostMiddleware

PORT=18643
URL=f'http://127.0.0.1:{PORT}'
lib=Library()
speech=SpeechService(lib)


@asynccontextmanager
async def lifespan(app):
    print('正在同步本机知识库，请稍候…',flush=True)
    print(lib.sync(),flush=True)
    loading=asyncio.create_task(speech.warm_up())
    try:
        print(f'数字人知识库   {URL}   按 Ctrl+C 停止',flush=True)
        if '--open' in sys.argv:
            import threading
            threading.Timer(1,webbrowser.open,args=(URL,)).start()
        yield
    finally:
        loading.cancel()
        await asyncio.gather(loading,return_exceptions=True)
        speech.stop()


app=FastAPI(title='数字人知识库',lifespan=lifespan,docs_url=None,redoc_url=None)
app.add_middleware(TrustedHostMiddleware,allowed_hosts=['127.0.0.1','localhost'])


@app.middleware('http')
async def local_only(request:Request, call_next):
    origin=request.headers.get('origin')
    if (origin and origin not in (URL,f'http://localhost:{PORT}')) or request.headers.get('sec-fetch-site')=='cross-site':
        return JSONResponse({'detail':'仅限本机同源访问'},403)
    if request.method=='POST' and request.headers.get('content-type','').split(';')[0].strip()!='application/json':
        return JSONResponse({'detail':'仅接收 JSON'},415)
    response=await call_next(request)
    response.headers['Cache-Control']='no-store'
    response.headers['Content-Security-Policy']="default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'"
    return response


class Question(BaseModel):
    model_config=ConfigDict(str_strip_whitespace=True,extra='forbid')
    base:Literal['school','game','career']
    question:str=Field(min_length=1,max_length=360)
    include_examples:bool=False
    previous:str=Field(default='',max_length=360)


class FreeChat(BaseModel):
    model_config=ConfigDict(str_strip_whitespace=True,extra='forbid',strict=True)
    avatar:int=Field(ge=0,le=2)
    turns:list[str]=Field(min_length=1,max_length=13)

    @field_validator('turns')
    @classmethod
    def validate_turns(cls, items):
        if len(items)%2 != 1 or any(not 0 < len(item) <= (1200 if i%2 else 500)
                                    for i,item in enumerate(items)):
            raise ValueError('请交替提交问题和回答，最后一项为问题')
        return items


@app.post('/api/chat')
def free_chat(q:FreeChat):
    return chat(q.avatar,q.turns)


@app.get('/')
def home():
    return FileResponse(Path(__file__).with_name('index.html'))


@app.get('/api/health')
def health():
    return dict(service='prism-knowledge',ready=True,chat=True,
                asr=dict(engine='FunASR',ready=speech.ready,**speech.dictionary_status()))


@app.post('/api/transcribe')
async def transcribe(request:Request):
    return await speech.recognize(request)


@app.get('/api/status')
def status():
    files=lib.inventory()
    for item in files:
        pages=[m[1] for note in item['notes'] if (m:=re.fullmatch(r'第(\d+)页文字过少，待检查或 OCR',note))]
        if pages:
            item['notes']=[s for s in item['notes'] if '页文字过少' not in s]
            item['notes'].append(f'{len(pages)} 页文字较少，建议检查或 OCR。页码为 '+ '、'.join(pages))
    return dict(bases=BASES,files=files,cloud=bool(KEY),notice=WARNING,
                semantic_enabled=speech.dictionary_status()['semantic_enabled'],last_semantic=speech.last_semantic)


@app.post('/api/sync')
def sync():
    try:
        return dict(changes=lib.sync(),**status())
    except (OSError,ValueError):
        raise HTTPException(409,'同步未完成，请检查三个目录是否存在、文件是否可读。仍保留上次索引。')


@app.post('/api/search')
def search(q:Question):
    rows=retrieve(lib,q.base,q.question,q.previous,include_examples=q.include_examples)
    return dict(base=q.base,status='found' if rows else 'insufficient',sources=rows,notice=WARNING)


@app.post('/api/ask')
def query(q:Question):
    return ask(lib,q.base,q.question,q.previous,q.include_examples)


@app.post('/api/stop')
def stop(request:Request):
    if request.headers.get('x-prism-action')!='stop' or 'origin' in request.headers or 'server' not in globals():
        raise HTTPException(403,'请使用本机停止脚本')
    server.should_exit=True
    return dict(stopping=True)


if __name__=='__main__':
    server=uvicorn.Server(uvicorn.Config(app,host='127.0.0.1',port=PORT,
                                        proxy_headers=False,access_log=False,log_level='warning'))
    server.run()
