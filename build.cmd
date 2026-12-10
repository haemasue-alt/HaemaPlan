@echo off
rem Builds HaemaPlan.exe with the C# compiler that ships with Windows (.NET Framework 4.x). Nothing to install.
rem   build.cmd          a development build (version 0.0.0: it never looks for updates by itself)
rem   build.cmd 1.0.7    a release build with that version number
rem Close the running launcher first, otherwise the exe is locked.
setlocal
cd /d "%~dp0"
set VER=%~1
if "%VER%"=="" set VER=0.0.0
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set REFS=/r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.Web.Extensions.dll" /r:"%FW%\System.Windows.Forms.dll" /r:"%FW%\System.Drawing.dll" /r:"%FW%\Microsoft.CSharp.dll" /r:"%FW%\System.Core.dll"
set OPTS=/nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /nowarn:1701,1702
echo [assembly: System.Reflection.AssemblyVersion("%VER%.0")]> "%~dp0Version.g.cs"
set SRC="%~dp0HaemaPlan.cs" "%~dp0Version.g.cs"
if exist "%~dp0app.ico" goto withicon
"%FW%\csc.exe" %OPTS% /out:"%~dp0HaemaPlan.exe" %REFS% %SRC%
if errorlevel 1 exit /b 1
start "" /wait "%~dp0HaemaPlan.exe" --icon "%~dp0app.ico"
:withicon
"%FW%\csc.exe" %OPTS% /out:"%~dp0HaemaPlan.exe" /win32icon:"%~dp0app.ico" %REFS% %SRC%
if errorlevel 1 exit /b 1
echo build ok %VER%
