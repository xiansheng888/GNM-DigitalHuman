"""Install pinned ModelScope ONNX assets into the private KnowledgeData directory."""
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
MODELS = HERE.parent / 'KnowledgeData' / 'asr' / 'models'
MANIFEST = json.loads((HERE/'asr-models.json').read_text('utf-8'))


def assets():
    for kind, model in MANIFEST.items():
        for filename, digest in model['files'].items():
            # ModelScope ships the ContextualParaformer graph and embedding under
            # mixed suffixes. The runtime selects both sans "_quant" as a pair.
            target = 'model.onnx' if kind == 'asr' and filename == 'model_quant.onnx' else filename
            yield MODELS/kind/target, model['repo'], filename, digest


def valid(path, digest):
    if not path.is_file():
        return False
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest() == digest


def fetch(item):
    path, repo, filename, digest = item
    if valid(path, digest):
        return
    path.parent.mkdir(exist_ok=True, parents=True)
    part = path.with_suffix(path.suffix + '.part')
    for url in [f'https://www.modelscope.cn/models/{repo}/resolve/master/{filename}',
                f'https://www.modelscope.cn/api/v1/models/{repo}/repo?Revision=master&FilePath={filename}']:
        proc = subprocess.run(['curl.exe' if sys.platform=='win32' else 'curl',
                               '-fsSL','--proto','=https','--proto-redir','=https',
                               '--connect-timeout','15','--max-time','1200','--retry','2',
                               '--speed-limit','1024','--speed-time','40',url,'-o',str(part)])
        if not proc.returncode and valid(part, digest):
            part.replace(path)
            print('OK', path.parent.name, path.name, path.stat().st_size, flush=True)
            return
    raise RuntimeError(f'Download or SHA-256 check failed for {repo}/{filename}')


if __name__ == '__main__':
    with ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(fetch, sorted(assets(), key=lambda x: x[2]!='model_quant.onnx')))
    print('All FunASR models verified.')
