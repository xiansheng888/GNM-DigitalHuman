import os
import sys
from pathlib import Path

DATA=Path(__file__).resolve().parent.parent/'KnowledgeData'
DOCS=DATA/'documents'
STORE=DATA/'database'
sys.path.insert(0,str(DATA/'runtime'))
os.environ['OPENBLAS_NUM_THREADS']='2'
os.environ['TOKENIZERS_PARALLELISM']='false'

import hashlib
import json
import logging
import re
import sqlite3
import threading
from contextlib import contextmanager
import jieba
import numpy as np
from encoder import Encoder
from documents import extract,SUPPORTED
from speech_terms import INDEX_VERSION, extract_terms

BASES={'school':'01_校务管理','game':'02_游戏开发','career':'03_就业辅导'}
VERSION='bge-small-zh-v1.5-cls-v1-parse4'
jieba.setLogLevel(logging.WARNING)
STOP=set('请问 我们 介绍 什么 怎么 如何 为什么 有哪些 哪些 能否 可以 是否 关于 需要 应该 多少 哪个 时候 这里 里面 请问一下 要求 文件 规定 公司 根据 告诉 一下 那么 还有 具体 这个 这些 哪儿 文档 资料 什么样 相关 我的 内容 如何处理 使用 时候 说明 知道 一个 请问 这个 有什么 的 在 是 吗 了 有 和 与 或 啊 给 我 请 对 该 时 呢 又 要 及 那 就 把 说 怎样 如果 做 不 会 中'.split())


def keywords(text):
    for segment in re.findall(r'[\u4e00-\u9fff]+|[a-z][a-z0-9_]*(?:#|\+\+)?|\d+(?:\.\d+)?',text.lower()):
        if segment.isascii():
            yield segment.replace('#','sharp').replace('++','plus')
            continue
        for token in jieba.cut_for_search(segment,HMM=False):
            if token not in STOP and token.strip():
                yield token
        for a,b in zip(segment,segment[1:]):
            if a not in STOP and b not in STOP and a+b not in STOP:
                yield a+b


def digest(data):
    return hashlib.sha256(data).hexdigest()


class Library:
    def __init__(self):
        STORE.mkdir(exist_ok=True,parents=True)
        self.mutex=threading.RLock()
        self.speech_terms={}
        self.model=Encoder(DATA/'models/bge-small-zh-v1.5')
        # A fully cached startup would otherwise load the segmenter on the first voice query.
        jieba.initialize()
        self.cache={}
        with self.db() as db:
            db.executescript("""
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS files(
                  path TEXT PRIMARY KEY,base TEXT,stamp TEXT,notes TEXT,status TEXT);
                CREATE TABLE IF NOT EXISTS passages(
                  id INTEGER PRIMARY KEY AUTOINCREMENT,path TEXT,location TEXT,section TEXT,body TEXT,vec BLOB);
                CREATE INDEX IF NOT EXISTS by_path ON passages(path);
                CREATE TABLE IF NOT EXISTS voice_index(
                  base TEXT PRIMARY KEY, version INTEGER, terms TEXT);
            """)
            for base in BASES:
                db.execute(f'CREATE VIRTUAL TABLE IF NOT EXISTS ft_{base} USING fts5(words)')

    @contextmanager
    def db(self):
        db=sqlite3.connect(STORE/'knowledge.sqlite',timeout=30)
        db.row_factory=sqlite3.Row
        try:
            with db:
                yield db
        finally:
            db.close()

    def inventory(self):
        with self.db() as db:
            rows=db.execute("""SELECT base,f.path,status,notes,count(p.id) AS chunks FROM files f
                             LEFT JOIN passages p ON f.path=p.path GROUP BY f.path ORDER BY f.path""")
            return [dict(dict(row),notes=json.loads(row['notes'])) for row in rows]

    def sync(self):
        with self.mutex:
            counters,snapshot=self._sync()
            self.speech_terms=snapshot
            return counters

    def _sync(self):
        counters=dict(updated=0,unchanged=0,removed=0,issues=0)
        with self.db() as db:
            old={r['path']:r['stamp'] for r in db.execute('SELECT * FROM files')}
            def clear(base,path):
                db.execute('DELETE FROM voice_index WHERE base=?',(base,))
                db.execute(f'DELETE FROM ft_{base} WHERE rowid IN (SELECT id FROM passages WHERE path=?)',(path,))
                db.execute('DELETE FROM passages WHERE path=?',(path,))
                db.execute('DELETE FROM files WHERE path=?',(path,))
                self.cache.pop(base,None)
            for base,folder in BASES.items():
                root=DOCS/folder
                if not root.is_dir() or root.is_symlink():
                    raise ValueError(f'请检查资料目录 {folder}')
                for file in sorted(root.rglob('*')):
                    rel=file.relative_to(DOCS).as_posix()
                    if (not file.is_file() or file.is_symlink() or not file.resolve().is_relative_to(root.resolve())
                        or any(p.startswith(('.','~$')) for p in Path(rel).parts)):
                        continue
                    data=file.read_bytes()
                    stamp=VERSION+('-scope1' if base=='school' else '')+digest(data)
                    if old.pop(rel,None)==stamp:
                        counters['unchanged']+=1
                        continue
                    notes=[]
                    items=[]
                    ext=file.suffix.lower()
                    status='ready'
                    if ext not in SUPPORTED:
                        notes.append('待 OCR 或转换为文字版' if ext in ('.png','.jpg','.jpeg','.webp') else '暂不支持该格式')
                        status='skipped'
                    else:
                        try:
                            items=list(extract(ext,data,notes))
                            if base=='school' and items:
                                # A redacted cover can omit the issuing company. Use document-level
                                # evidence so that scope is preserved on later pages as well.
                                intro='\n'.join(body for _,_,body in items[:10])
                                if ('员工' in intro and re.search('公司总人数|本公司|公司员工|公司组织架构',intro)):
                                    notes.append('正文涉及公司员工制度，不作为校规依据')
                                    items=[(loc,'企业制度 · '+title if title else '企业制度',body)
                                           for loc,title,body in items]
                                elif '模拟教务平台' in intro:
                                    notes.append('包含模拟教务流程，仅供试用')
                                    items=[(loc,'模拟流程 · '+title,body) for loc,title,body in items]
                            if not items:
                                notes.append('未提取到正文，请检查格式或进行 OCR')
                                status='empty'
                        except Exception as ex:
                            notes.append('解析失败，请检查文件是否加密或损坏 · '+type(ex).__name__)
                            status='error'
                            stamp=''
                    clear(base,rel)
                    db.execute('INSERT INTO files VALUES(?,?,?,?,?)',(rel,base,stamp,json.dumps(notes),status))
                    for location,section,body in items:
                        text=f'{file.stem} {section} {body}'
                        vec=self.model.encode(text)
                        cur=db.execute('INSERT INTO passages(path,location,section,body,vec) VALUES(?,?,?,?,?)',
                                       (rel,location,section,body,vec.tobytes()))
                        db.execute(f'INSERT INTO ft_{base}(rowid,words) VALUES(?,?)',
                                   (cur.lastrowid,' '.join(keywords(text))))
                    counters['updated']+=1
                    counters['issues']+=int(status!='ready')
            for path in old:
                base=db.execute('SELECT base FROM files WHERE path=?',(path,)).fetchone()[0]
                clear(base,path)
                counters['removed']+=1
            snapshot={}
            for base in BASES:
                row=db.execute('SELECT terms FROM voice_index WHERE base=? AND version=?',
                               (base,INDEX_VERSION)).fetchone()
                if row:
                    snapshot[base]=tuple(json.loads(row[0]))
                else:
                    snapshot[base]=extract_terms(db,base,STOP)
                    db.execute('INSERT OR REPLACE INTO voice_index VALUES(?,?,?)',
                               (base,INDEX_VERSION,json.dumps(snapshot[base],ensure_ascii=False)))
        return counters,snapshot

    def search(self,base,question,limit=5):
        if base not in BASES:
            raise ValueError('未知知识库')
        terms=list(dict.fromkeys(keywords(question)))[:80]
        if not terms:return []
        with self.mutex,self.db() as db:
            if base not in self.cache:
                ids,vecs=[],[]
                for row in db.execute('SELECT id,vec FROM passages JOIN files USING(path) WHERE base=?',(base,)):
                    ids.append(row['id'])
                    vecs.append(np.frombuffer(row['vec'],dtype='<f4'))
                if not ids:return []
                self.cache[base]=ids,np.stack(vecs),{idx:i for i,idx in enumerate(ids)}
            ids,vecs,offsets=self.cache[base]
            sims=vecs @ self.model.encode(question,query=True)
            dense={ids[i]:(rank,float(sims[i])) for rank,i in enumerate(np.argsort(-sims)[:32])}
            rows=db.execute(f'SELECT rowid FROM ft_{base} WHERE ft_{base} MATCH ? ORDER BY rank LIMIT 32',
                            (' OR '.join('"'+t+'"' for t in terms),))
            lex={r[0]:rank for rank,r in enumerate(rows)}
            scores=[]
            for idx in set(dense)|set(lex):
                row=db.execute('SELECT id,path,location,section,body FROM passages WHERE id=?',(idx,)).fetchone()
                text=' '.join((Path(row['path']).stem,row['section'],row['body'])).lower().replace('#','sharp').replace('++','plus')
                important=[t for t in terms if len(t)>1 or t.isascii()] or terms
                hits=[t for t in important if t in text]
                coverage=len(hits)/len(important)
                rank,sim=dense.get(idx,(None,float(sims[offsets[idx]])))
                score=(.37/(1+rank/8) if rank is not None else 0)+(.38/(1+lex[idx]/8) if idx in lex else 0)+.25*coverage
                scores.append(dict(dict(row),score=round(score,4),semantic=round(sim,4),matches=hits))
            return sorted(scores,key=lambda r:(-r['score'],r['id']))[:limit]


if __name__=='__main__':
    lib=Library()
    print(lib.sync())
    for item in lib.inventory():print(item)
