@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:GtaViPresence.exe /resource:src\places.txt,places.txt /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\Program.cs
