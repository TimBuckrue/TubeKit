@echo off
rem Moves a Unity project onto TubeKit for Unity in RETUBED, for a project whose copy was put in by hand or names an
rem old install. Double-click this file, or drop the project's folder onto it.
rem It shows what it found and asks before it changes anything. Old copies go to the Recycle Bin, never deleted for good.
rem It runs TubeKit's tool unity-update with RETUBED's own Python, and changes nothing outside the project's Assets and
rem Packages folders.
setlocal
title Update a Unity project to TubeKit for Unity in RETUBED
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
echo There is no RETUBED in that folder.
goto done

:have_retubed
echo This moves a Unity project onto TubeKit for Unity in RETUBED, so it follows TubeKit's updates.
echo.
set "FOLDER=%~1"
if defined FOLDER goto have_folder
echo Drop the project's folder onto this window, or type its path. Then press Enter.
set /p "FOLDER=The Unity project's folder, the one you open in Unity Hub: "
if not defined FOLDER goto done
set "FOLDER=%FOLDER:"=%"

:have_folder
echo.
"%RETUBED%\app\python\python.exe" -E -s "%KIT%tools\tubekit.py" unity-update "%FOLDER%"

:done
echo.
pause
