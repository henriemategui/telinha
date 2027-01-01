@echo off
rem Builds P2PScreenShare.exe with the compiler that ships with Windows.
cd /d "%~dp0src"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @refs.rsp /target:winexe /out:..\P2PScreenShare.exe *.cs
