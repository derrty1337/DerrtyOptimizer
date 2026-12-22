@echo off
setlocal
pushd "%~dp0" || exit /b 1
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:exe /platform:x64 /optimize+ /debug- /warnaserror /codepage:65001 /win32manifest:src\app.manifest /win32icon:src\app.ico /r:System.Management.dll /out:Optimizer.exe src\*.cs
set "BUILD_ERR=%ERRORLEVEL%"
popd
if not defined CI pause
endlocal & exit /b %BUILD_ERR%
