@echo off
setlocal
set "ADB=%ProgramFiles%\Unity\Hub\Editor\2022.3.62f1c1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
if not exist "%ADB%" set "ADB=adb.exe"
if /i "%~1"=="disconnect" (
    "%ADB%" -d reverse --remove tcp:18643
    exit /b
)
curl.exe --noproxy "*" -fsS --max-time 3 http://127.0.0.1:18643/api/health 2>nul | findstr /C:"prism-knowledge" >nul
if errorlevel 1 (
    echo Run Start-Knowledge.cmd first. Wait until the page opens and try again.
    pause
    exit /b 1
)
"%ADB%" -d reverse tcp:18643 tcp:18643
if errorlevel 1 (
    echo Connect one unlocked USB device and authorize USB debugging.
    pause
    exit /b 1
)
echo USB knowledge link is active for this connection.
exit /b 0
