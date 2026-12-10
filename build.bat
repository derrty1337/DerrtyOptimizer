@echo off
cd /d C:\Optimizer
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /out:Optimizer.exe Optimizer.cs
pause