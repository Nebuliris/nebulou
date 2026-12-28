@echo off
rem Compile avec le compilateur C# deja fourni par Windows.
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:ChatCurseur.exe /lib:"%F%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
