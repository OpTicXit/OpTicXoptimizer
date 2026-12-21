@echo off
rem First sign-in after installing from the OpTicX ISO. Installs OpTicX and opens its welcome; no profile is applied here.
setlocal
set "D=%WINDIR%\Setup\OpTicX"
set "LOG=%D%\first-logon.log"
if not exist "%D%\app\OpTicX.Cli.exe" exit /b 0
if exist "%LOG%" exit /b 0
echo %DATE% %TIME% start> "%LOG%"
del "%ProgramData%\Microsoft\Windows\Start Menu\Programs\StartUp\OpTicX.cmd" >nul 2>&1
"%D%\app\OpTicX.Cli.exe" --install >> "%LOG%" 2>&1
rem Dark theme (Settings > Personalization > Colors changes it back).
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize" /v AppsUseLightTheme /t REG_DWORD /d 0 /f >> "%LOG%" 2>&1
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize" /v SystemUsesLightTheme /t REG_DWORD /d 0 /f >> "%LOG%" 2>&1
rem Settings > System > About: OpTicX logo and site.
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation" /v Manufacturer /t REG_SZ /d "OpTicX" /f >> "%LOG%" 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation" /v SupportURL /t REG_SZ /d "https://opticxoptimizer-site.vercel.app/" /f >> "%LOG%" 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation" /v Logo /t REG_SZ /d "%D%\oem-logo.bmp" /f >> "%LOG%" 2>&1
rem The welcome opens now; the slower work goes on behind it.
start "" "%ProgramFiles%\OpTicXoptimizer\OpTicXoptimizer.exe" --first-boot
rem Space: no hibernation file, no reserved storage (powercfg /hibernate on and the Settings switch undo them).
rem A laptop keeps hibernation: with the battery critical, Windows needs it to save open work.
powershell.exe -NoProfile -Command "exit [int][bool](Get-CimInstance Win32_Battery)"
if not errorlevel 1 powercfg /hibernate off >> "%LOG%" 2>&1
dism /Online /Set-ReservedStorageState /State:Disabled /NoRestart >> "%LOG%" 2>&1
rem Our answer file was replaced, so this did not run during Setup.
if not exist "%D%\specialize.log" powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%D%\specialize.ps1"
rem Compact OS after the next restart, with low priority: done now it competes with the programs the welcome installs.
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce" /v OpTicXCompact /t REG_SZ /d "cmd /c start \"\" /min /low compact.exe /compactos:always" /f >> "%LOG%" 2>&1
rd /s /q "%D%\app"
exit /b 0
