@echo off
rem Builds the mod and installs it into RETUBED to try it. Close the game first.
rem The RETUBED folder comes from "retubed" in tubekit.json. TubeKit's tools come from TubeKit's folder in
rem RETUBED's plugins, or from TUBEKIT_TOOLS when you set it.
setlocal
cd /d "%~dp0"
call "%~dp0tools.cmd" build --install %*
set CODE=%ERRORLEVEL%
echo %CMDCMDLINE% | find /i "/c" >nul && pause
exit /b %CODE%
