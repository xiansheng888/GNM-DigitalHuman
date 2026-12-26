@echo off
setlocal
curl.exe --noproxy "*" -fsS --max-time 5 -H "Content-Type: application/json" -H "X-Prism-Action: stop" -d "{}" http://127.0.0.1:18643/api/stop
if errorlevel 1 (
    echo Could not reach the local knowledge server.
    pause
)
