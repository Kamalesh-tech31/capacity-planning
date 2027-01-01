@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
if exist EnginePlanner goto exists
if exist BuildPlanner.exe goto exists
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%FX%\csc.exe" /nologo /codepage:65001 /out:BuildPlanner.exe EnginePlanner-Source.txt && BuildPlanner.exe
if errorlevel 1 goto failed
if /i "%~1"=="/build-only" goto done
start "" "EnginePlanner\EnginePlanner.exe"
if errorlevel 1 goto failed
:done
popd
exit /b 0
:exists
echo Previous build found. Open EnginePlanner\EnginePlanner.exe or use a fresh folder.
:failed
echo Build or launch stopped. Check the messages above.
popd
exit /b 1
