@echo off
rem Builds HaemaPlan.exe with the C# compiler that ships with Windows (.NET Framework 4.x). Nothing to install.
rem   build.cmd                             a development build (version 0.0.0: it never looks for updates by itself)
rem   build.cmd 1.0.7                       a release build with that version number
rem   build.cmd 1.0.7 team.json             the same, with team.json inside it as the plan a first run starts with
rem   build.cmd 1.0.7 team.json out\My.exe  the same, written to another file
rem Close the running launcher first, otherwise the exe is locked.
setlocal
set VER=%~1
if "%VER%"=="" set VER=0.0.0
set START=
set RES=
if not "%~2"=="" set START=%~f2
set OUT=%~dp0HaemaPlan.exe
if not "%~3"=="" set OUT=%~f3
cd /d "%~dp0"
if "%START%"=="" goto nostart
if not exist "%START%" echo no such starting plan: %START%& exit /b 1
set RES=/resource:"%START%",plan.start.json
:nostart
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set REFS=/r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.Web.Extensions.dll" /r:"%FW%\System.Windows.Forms.dll" /r:"%FW%\System.Drawing.dll" /r:"%FW%\Microsoft.CSharp.dll" /r:"%FW%\System.Core.dll"
set OPTS=/nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /nowarn:1701,1702
echo [assembly: System.Reflection.AssemblyVersion("%VER%.0")]> "%~dp0Version.g.cs"
set SRC="%~dp0HaemaPlan.cs" "%~dp0Version.g.cs"
if exist "%~dp0app.ico" goto withicon
"%FW%\csc.exe" %OPTS% /out:"%OUT%" %REFS% %SRC%
if errorlevel 1 exit /b 1
start "" /wait "%OUT%" --icon "%~dp0app.ico"
:withicon
"%FW%\csc.exe" %OPTS% /out:"%OUT%" /win32icon:"%~dp0app.ico" %RES% %REFS% %SRC%
if errorlevel 1 exit /b 1
echo build ok %VER%
