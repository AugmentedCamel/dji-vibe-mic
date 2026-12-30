@echo off
rem Builds with the C# compiler that ships with Windows. Quit the app first. "build.cmd test" runs the logic tests.
cd /d "%~dp0"
set FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if "%1"=="test" (
  "%FX%\csc.exe" /nologo /out:Tests.exe Core.cs Tests.cs /r:System.Windows.Forms.dll && Tests.exe
  exit /b
)
"%FX%\csc.exe" /nologo /target:winexe /out:DjiMicButton.exe /win32icon:mic.ico /lib:"%FX%\WPF" Core.cs Native.cs App.cs Window.cs Ui.cs Pill.cs MicWatch.cs TextWatch.cs /res:mic.ico,mic.ico /res:..\Resources\Practice\Rest.png,Rest.png /res:..\Resources\Practice\Down.png,Down.png /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll
