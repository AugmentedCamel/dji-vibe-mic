@echo off
rem Builds with the C# compiler that ships with Windows. "build.cmd test" replays the shared cases instead.
cd /d "%~dp0"
set FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if "%1"=="test" (
  "%FX%\csc.exe" /nologo /out:Tests.exe Gesture.cs Tests.cs /r:System.Web.Extensions.dll && Tests.exe ..\Tests
  exit /b
)
"%FX%\csc.exe" /nologo /target:winexe /out:MicMiniPractice.exe Gesture.cs Receiver.cs Practice.cs /r:System.Windows.Forms.dll /r:System.Drawing.dll
