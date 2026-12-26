@echo off
cd /d "%~dp0"
taskkill /im Blocks.exe /f >nul 2>&1
timeout /t 1 >nul
powershell -NoProfile -ExecutionPolicy Bypass -File "make_icon.ps1"
set ICON_ARG=
if exist "Blocks.ico" set ICON_ARG=/win32icon:Blocks.ico
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /target:winexe /out:Blocks.exe %ICON_ARG% /r:System.Windows.Forms.dll /r:System.Drawing.dll *.cs
if errorlevel 1 (pause & exit /b 1)
start "" Blocks.exe
