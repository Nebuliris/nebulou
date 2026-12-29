@echo off
rem Compile avec le compilateur C# deja fourni par Windows : rien a installer.
setlocal enabledelayedexpansion
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set RES=/resource:animations.json,animations.json /resource:src\Fenetre.xaml,Fenetre.xaml
for %%A in (animaux\*.animal) do set RES=!RES! /resource:%%A,%%~nxA
for %%A in (sons\*.wav) do set RES=!RES! /resource:%%A,%%~nxA
set ICO=
if exist src\icone.ico set ICO=/win32icon:src\icone.ico
"%F%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 /out:ChatCurseur.exe %ICO% /win32manifest:src\app.manifest /lib:"%F%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:UIAutomationProvider.dll /r:UIAutomationTypes.dll %RES% src\*.cs
exit /b %ERRORLEVEL%
