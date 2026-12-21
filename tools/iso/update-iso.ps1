# Puts a newer OpTicX and first sign-in scripts on an ISO already built by build-iso.ps1, in seconds: the Windows images are not touched and no administrator is needed.
# Setup copies sources\$OEM$\$$ over C:\Windows after applying the image, so these files replace the image's older copies.
param(
    [Parameter(Mandatory)][string]$Media,      # the "media" folder build-iso.ps1 left in its work folder
    [Parameter(Mandatory)][string]$AppDir,     # OpTicX app layout (app + CLI + catalog)
    [Parameter(Mandatory)][string]$OutIso,
    [string]$Programs                           # folder filled by get-programs.ps1: installed by the welcome without internet
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $here 'iso-writer.ps1')
# No Panther folder here: Rufus fails when it already exists, and the menu removes only what Rufus leaves in it.
$ox = Join-Path $Media 'sources\$OEM$\$$\Setup\OpTicX'
if (Test-Path -LiteralPath $ox) { Remove-Item -LiteralPath $ox -Recurse -Force }
New-Item -ItemType Directory -Force "$ox\app" | Out-Null
robocopy $AppDir "$ox\app" /E /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy app failed: $LASTEXITCODE" }
if ($Programs) { Copy-Item -LiteralPath $Programs -Destination "$ox\programs" -Recurse }
foreach ($f in 'first-logon.cmd', 'specialize.ps1') { Copy-Item (Join-Path $here $f) $ox }
New-BootIso -Folder $Media -Iso $OutIso -Label 'OPTICX_W11' | Out-Null
'{0} ({1:N2} GB)' -f $OutIso, ((Get-Item $OutIso).Length / 1GB)
exit 0
