@echo off
rem Runs one of TubeKit's tools on this mod with RETUBED's own Python, such as:
rem   tools.cmd build --install
rem   tools.cmd package
rem   tools.cmd test --suite main
setlocal
cd /d "%~dp0"
for /f "usebackq delims=" %%R in (`powershell -NoProfile -Command "(Get-Content -Raw 'tubekit.json' | ConvertFrom-Json).retubed"`) do set "RETUBED=%%R"
if not defined RETUBED set "RETUBED=C:\RETUBED"
set "PY=%RETUBED%\app\python\python.exe"
if not exist "%PY%" (
  echo RETUBED was not found in %RETUBED%. Set "retubed" in tubekit.json to your RETUBED folder.
  exit /b 2
)
set "TK="
if defined TUBEKIT_TOOLS if exist "%TUBEKIT_TOOLS%\tubekit.py" set "TK=%TUBEKIT_TOOLS%\tubekit.py"
if not defined TK for /d %%D in ("%RETUBED%\recompdata\mods\BepInEx\plugins\*") do if exist "%%D\tools\tubekit.py" set "TK=%%D\tools\tubekit.py"
if not defined TK (
  echo TubeKit's tools were not found. Install TubeKit on RETUBED's Mods page, then try again.
  exit /b 2
)
"%PY%" -E -s "%TK%" %*
exit /b %ERRORLEVEL%
