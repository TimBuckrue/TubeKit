@echo off
rem Runs the self-test on the desktop, no headset needed. Close the game first. It starts the game in a window with
rem its own saves and its own set of mods (yours stay as they are), and says PASS or FAIL.
setlocal
cd /d "%~dp0"
call "%~dp0tools.cmd" test --suite main %*
set CODE=%ERRORLEVEL%
echo %CMDCMDLINE% | find /i "/c" >nul && pause
exit /b %CODE%
