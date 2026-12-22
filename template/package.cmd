@echo off
rem Makes the players' zip in dist, checked. Share that file: players drop it on RETUBED's Mods page.
setlocal
cd /d "%~dp0"
call "%~dp0tools.cmd" package %*
set CODE=%ERRORLEVEL%
echo %CMDCMDLINE% | find /i "/c" >nul && pause
exit /b %CODE%
