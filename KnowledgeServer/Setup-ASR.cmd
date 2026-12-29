@echo off
setlocal
cd /d "%~dp0.."
set "PYTHONUTF8=1"
set "ASR_ENV=KnowledgeData\asr\.venv"
where uv.exe >nul 2>&1
if errorlevel 1 (
    echo Install uv first: python -m pip install uv
    goto failed
)
if not exist "KnowledgeData\runtime\pypinyin\__init__.py" (
    uv pip install --target KnowledgeData\runtime --no-deps --index-url https://pypi.org/simple pypinyin==0.55.0
    if errorlevel 1 goto failed
)
if not exist "%ASR_ENV%\Scripts\python.exe" (
    uv venv --python 3.11 "%ASR_ENV%" --no-project
    if errorlevel 1 goto failed
)
uv pip install --python "%ASR_ENV%\Scripts\python.exe" --index-url https://pypi.org/simple funasr-onnx==0.4.13 numpy==1.26.4 onnxruntime==1.32.0 kaldi-native-fbank==1.24.0 setuptools==80.10.2
if errorlevel 1 goto failed
"%ASR_ENV%\Scripts\python.exe" -B KnowledgeServer\prepare_asr.py
if errorlevel 1 goto failed
echo FunASR installed. Restart the knowledge server to load the models.
exit /b 0

:failed
echo FunASR setup failed. Check the output above.
pause
exit /b 1
