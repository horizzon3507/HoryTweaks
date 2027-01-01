@echo off
rem HoryTweaks installer for Command Prompt. It runs install.ps1 of the same release.
rem   curl -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.cmd -o "%TEMP%\ht.cmd" && "%TEMP%\ht.cmd"
rem Options: -Dir "C:\path\Among Us", -Uninstall, -Force
setlocal
set "HT_FROM=%HT_SOURCE%"
if not defined HT_FROM set "HT_FROM=https://github.com/horizzon3507/HoryTweaks/releases/download/@VERSION@"
set "HT_SCRIPT=%TEMP%\HoryTweaks-%RANDOM%%RANDOM%.ps1"
curl.exe -fsSL "%HT_FROM%/install.ps1" -o "%HT_SCRIPT%"
if errorlevel 1 (
    echo Error: could not download the installer. Check your internet connection.
    exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%HT_SCRIPT%" %*
set "HT_CODE=%ERRORLEVEL%"
del /q "%HT_SCRIPT%" 2>nul
exit /b %HT_CODE%
