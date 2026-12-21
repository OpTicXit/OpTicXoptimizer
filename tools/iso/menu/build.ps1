# Compiles menu.exe with Visual Studio's C++ tools (static runtime: the boot environment has no Visual C++).
param([Parameter(Mandatory)][string]$OutDir)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Visual Studio C++ tools not found' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$bat = Join-Path $OutDir 'build.cmd'
"@call `"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul`r`n@cl /nologo /utf-8 /std:c++17 /O2 /MT /EHsc /W3 `"$here\menu.cpp`" /Fo`"$OutDir\\`" /Fe`"$OutDir\menu.exe`" /link /SUBSYSTEM:WINDOWS ole32.lib" | Set-Content $bat -Encoding Default
& cmd.exe /c $bat
if ($LASTEXITCODE -ne 0) { throw "cl failed: $LASTEXITCODE" }
