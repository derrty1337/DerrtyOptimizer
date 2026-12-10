@echo off
pushd "%~dp0"
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /out:Optimizer.exe src\*.cs
set "BUILD_ERR=%ERRORLEVEL%"
popd
pause
exit /b %BUILD_ERR%
