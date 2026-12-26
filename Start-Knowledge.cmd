@echo off
setlocal
cd /d "%~dp0"
set PYTHONUTF8=1
curl.exe --noproxy "*" -fsS --max-time 2 http://127.0.0.1:18643/api/health 2>nul | findstr /C:"prism-knowledge" >nul
if not errorlevel 1 (
    start "" "http://127.0.0.1:18643/"
    exit /b 0
)
python -B -u KnowledgeServer\app.py --open
if errorlevel 1 pause
