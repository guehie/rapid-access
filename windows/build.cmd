@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 goto failed
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "out" mkdir "out"
"%CSC%" -nologo -codepage:65001 -target:winexe -win32icon:RapidAccess.ico -r:Microsoft.CSharp.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Web.Extensions.dll -resource:Guide.png,RAK3.Guide.png -out:out\RapidAccess.exe MainForm.cs Core.cs Widgets.cs PrintPage.cs PrintRes.cs RAKDaemon.cs
if errorlevel 1 goto failed
popd
echo Build complete in windows\out
exit /b 0
:failed
echo Check the .NET Framework compiler and errors above.
pause
exit /b 1
