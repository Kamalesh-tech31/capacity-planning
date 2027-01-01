@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 exit /b 1
set "preview="
if /I "%~1"=="demo" set "preview=-SampleView"
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File ".\src\build.ps1" -Verify -Sprint %preview%
if errorlevel 1 goto failed
if /I "%~1"=="test" goto done
if /I "%~1"=="demo" goto done
start "" ".\EnginePlanner-Compare.exe"
:done
popd
exit /b 0
:failed
echo Build or checks failed. The app was not started.
if /I not "%~1"=="test" pause
popd
exit /b 1
