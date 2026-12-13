@echo off
setlocal
cd /d "%~dp0"

set "STOCKNOTICE_EXE=%~dp0build\StockNotice.exe"
if not exist "%STOCKNOTICE_EXE%" (
    echo StockNotice.exe was not found. Run build.ps1 first.
    pause
    exit /b 1
)

rem Use the signed Windows command host for local launches. This avoids the
rem Explorer SmartScreen prompt for an unsigned locally built exe without
rem changing the machine-wide SmartScreen policy. Distributed builds should
rem still be signed with a trusted code-signing certificate.
start "" "%STOCKNOTICE_EXE%" %*
