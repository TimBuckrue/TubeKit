@echo off
rem Makes a Unity project for a mod, with TubeKit for Unity in it. Double-click this file.
rem It asks for the project's folder and the mod's name, then runs TubeKit's tool unity-new with RETUBED's own Python.
rem It installs nothing and changes nothing outside the folder you name.
setlocal
title New Unity project for a TubeKit mod
set "KIT=%~dp0"
set "RETUBED="
rem TubeKit's folder is <RETUBED>\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit: RETUBED is five folders up
for %%D in ("%KIT%..\..\..\..\..") do if exist "%%~fD\app\python\python.exe" set "RETUBED=%%~fD"
if not defined RETUBED if defined TUBEKIT_RETUBED if exist "%TUBEKIT_RETUBED%\app\python\python.exe" set "RETUBED=%TUBEKIT_RETUBED%"
if not defined RETUBED if exist "C:\RETUBED\app\python\python.exe" set "RETUBED=C:\RETUBED"
if defined RETUBED goto have_retubed
echo RETUBED was not found from this folder.
set /p "RETUBED=Your RETUBED folder, the one with RETUBED.exe in it: "
if not defined RETUBED goto done
set "RETUBED=%RETUBED:"=%"
if exist "%RETUBED%\app\python\python.exe" goto have_retubed
echo There is no RETUBED in %RETUBED%.
goto done

:have_retubed
echo This makes a new Unity project for your mod, with TubeKit for Unity in it.
echo RETUBED: %RETUBED%
echo.
set "FOLDER="
set /p "FOLDER=Folder for the project, a new or an empty one, such as C:\MyMod: "
if not defined FOLDER goto done
set "FOLDER=%FOLDER:"=%"
set "NAME="
set /p "NAME=Your mod's name, such as My Mod: "
if not defined NAME set "NAME=My Mod"
set "NAME=%NAME:"=%"
echo.
"%RETUBED%\app\python\python.exe" -E -s "%KIT%tools\tubekit.py" unity-new "%FOLDER%" --name "%NAME%"

:done
echo.
pause
