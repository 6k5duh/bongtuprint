@echo off
setlocal
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%compiler%" /nologo /target:winexe /platform:anycpu /win32icon:assets\BongtuPrint.ico /resource:assets\BongtuPrint.ico,Bongtu.BongtuPrint.ico /optimize+ /codepage:65001 /out:dist\BongtuPrint.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll src\*.cs
exit /b %errorlevel%
