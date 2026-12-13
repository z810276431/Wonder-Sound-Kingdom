@echo off
setlocal
pushd "%~dp0"
where pwsh.exe >nul 2>nul
if errorlevel 1 (
    echo PowerShell 7 is required. Install it from https://aka.ms/powershell-release?tag=stable
    pause
    popd
    exit /b 1
)
pwsh.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\Start-Release.ps1" %*
set "release_exit=%errorlevel%"
echo.
if not "%release_exit%"=="0" echo Release failed. Read the message and log above.
pause
popd
exit /b %release_exit%
