@echo off
rem In the image's Startup folder. Only matters when the USB tool (Rufus, for example) replaced our answer file:
rem then first-logon.cmd never ran, so it starts from here and Windows asks for permission once.
if not exist "%WINDIR%\Setup\OpTicX\app\OpTicX.Cli.exe" exit /b 0
if exist "%WINDIR%\Setup\OpTicX\first-logon.log" exit /b 0
start "" /min powershell.exe -NoProfile -WindowStyle Hidden -Command "Start-Process -Verb RunAs -WindowStyle Hidden -FilePath \"$env:WINDIR\Setup\OpTicX\first-logon.cmd\""
