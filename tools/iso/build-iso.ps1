# Builds the OpTicX Windows 11 ISO from Microsoft's official ISO. Run as administrator (DISM needs it).
# Light, not stripped: only Home Single Language and Pro (each ISO's language), in install.wim (faster to install than an ESD, larger); Setup removes the preinstalled apps that games don't need (specialize.ps1).
# Windows Update, Defender, the Store, Xbox, Game Pass and WinRE stay. Disk selection in Setup stays manual.
# The edition list gets one entry per OpTicX profile, always with the app; nothing is applied without the user's confirmation.
param(
    [Parameter(Mandatory)][string[]]$SourceIso,  # official ISOs; the first one gives Setup its language
    [Parameter(Mandatory)][string]$AppDir,     # OpTicX app layout (app + CLI + catalog)
    [Parameter(Mandatory)][string]$Work,       # empty work folder on a disk with ~25 GB free
    [Parameter(Mandatory)][string]$OutIso
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $here 'iso-writer.ps1')
. (Join-Path $here 'wim-xml.ps1')
. (Join-Path $here 'offline-reg.ps1')

New-Item -ItemType Directory -Force $Work | Out-Null
Start-Transcript (Join-Path $Work 'build.log') | Out-Null
$media = Join-Path $Work 'media'; $mount = Join-Path $Work 'mount'
function Step($t) { Write-Host ("[{0:HH:mm:ss}] {1}" -f (Get-Date), $t) }
function Dism { & dism.exe @args; if ($LASTEXITCODE -ne 0) { throw "dism $($args -join ' ') failed: $LASTEXITCODE" } }

$profiles = [ordered]@{ seguro = 'Seguro'; competitivo = 'Competitivo'; extremo = 'Extremo'; torneo = 'Torneo'; hardcore = 'Hardcore' }
$editions = [ordered]@{ 'Windows 11 Home Single Language' = 'Home SL'; 'Windows 11 Pro' = 'Pro' }
$langs = @{ 'es-mx' = 'ES'; 'es-es' = 'ES'; 'en-us' = 'EN'; 'en-gb' = 'EN' }

try {
    if (Test-Path $mount) { & dism.exe /Unmount-Image /MountDir:$mount /Discard | Out-Null }
    foreach ($d in $media, $mount) { if (Test-Path $d) { Remove-Item -LiteralPath $d -Recurse -Force }; New-Item -ItemType Directory $d | Out-Null }
    Get-ChildItem $Work -Filter '*.wim' | Remove-Item -Force
    $out = Join-Path $media 'sources\install.wim'
    & (Join-Path $here 'menu\build.ps1') -OutDir (Join-Path $Work 'menu')
    $names = @()
    $first = $true
    foreach ($iso in $SourceIso) {
        Step "Abriendo $(Split-Path -Leaf $iso)"
        $img = Mount-DiskImage -ImagePath $iso -PassThru
        $src = ($img | Get-Volume).DriveLetter + ':'
        $parts = @()
        try {
            if ($first) {
                robocopy $src $media /E /XF install.wim install.esd /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
                if ($LASTEXITCODE -ge 8) { throw "robocopy failed: $LASTEXITCODE" }
                attrib -r "$media\*" /S /D | Out-Null
                # Setup's own switches, in the installer's registry (boot.wim, image 2). Not an answer file on the media:
                # Setup would copy it over Windows\Panther\unattend.xml and the first sign-in command would be lost.
                Step 'Quitando los requisitos de Windows 11 en el instalador'
                Dism /Mount-Image /ImageFile:"$media\sources\boot.wim" /Index:2 /MountDir:$mount
                Set-HiveOnes "$mount\Windows\System32\config\SYSTEM" 'Setup\LabConfig' 'BypassTPMCheck', 'BypassSecureBootCheck', 'BypassRAMCheck', 'BypassCPUCheck', 'BypassStorageCheck'
                Step 'Poniendo el fondo de OpTicX en el instalador'
                & (Join-Path $here 'setup-art.ps1') -Logo (Join-Path $here '..\..\assets\brand\png\logo-dark.png') -Replace "$mount\sources\background.bmp", "$mount\Windows\System32\setup.bmp", "$mount\Windows\System32\winpe.jpg", "$media\sources\background_cli.bmp"
                Step 'Poniendo el menú de OpTicX en el instalador'
                New-Item -ItemType Directory -Force "$mount\OpTicX" | Out-Null
                Copy-Item (Join-Path $Work 'menu\menu.exe') "$mount\OpTicX"
                Copy-Item (Join-Path $here 'unattend.xml') "$mount\OpTicX"
                Copy-Item "$mount\Windows\System32\winpe.jpg" "$mount\OpTicX\background.jpg"
                Copy-Item (Join-Path $here 'winpeshl.ini') "$mount\Windows\System32"
                Dism /Unmount-Image /MountDir:$mount /Commit
                Set-WimImageNames -Path "$media\sources\boot.wim" -Names @{}, @{ Windows = (Get-WimWindows "$src\sources\boot.wim" 2) }
                $first = $false
            }
            $all = Get-WindowsImage -ImagePath "$src\sources\install.wim"
            foreach ($ed in $editions.Keys) {
                $hit = $all | Where-Object { $_.ImageName -eq $ed }
                if (-not $hit) { throw "$ed not found in $iso" }
                $lang = (Get-WindowsImage -ImagePath "$src\sources\install.wim" -Index $hit.ImageIndex).Languages[0].ToLowerInvariant() -replace '\s.*$'
                $tag = if ($langs[$lang]) { $langs[$lang] } else { $lang }
                $wim = Join-Path $Work ("{0}-{1}.wim" -f $tag, $editions[$ed].Replace(' ', ''))
                Step "Sacando $ed ($tag)"
                Dism /Export-Image /SourceImageFile:"$src\sources\install.wim" /SourceIndex:$($hit.ImageIndex) /DestinationImageFile:$wim /Compress:max
                $parts += @{ Wim = $wim; Windows = (Get-WimWindows "$src\sources\install.wim" $hit.ImageIndex); Label = "Windows 11 $($editions[$ed]) ($tag)" }
            }
        }
        finally { Dismount-DiskImage -ImagePath $iso | Out-Null }

        foreach ($part in $parts) {
            $wim = $part.Wim
            Step "Montando $($part.Label)"
            Dism /Mount-Image /ImageFile:$wim /Index:1 /MountDir:$mount
            Step 'Añadiendo los ajustes de la instalación'
            # Answer file inside every image: local account, no network page, and the OpTicX command if the image has it. No disk settings.
            New-Item -ItemType Directory -Force (Join-Path $mount 'Windows\Panther') | Out-Null
            Copy-Item (Join-Path $here 'unattend.xml') (Join-Path $mount 'Windows\Panther\unattend.xml')
            # Preinstalled apps and BypassNRO are handled during Setup, not here: that needs no offline DISM session or loaded hives.
            New-Item -ItemType Directory -Force (Join-Path $mount 'Windows\Setup\OpTicX') | Out-Null
            Copy-Item (Join-Path $here 'specialize.ps1') (Join-Path $mount 'Windows\Setup\OpTicX')
            Step 'Añadiendo OpTicX'
            $ox = Join-Path $mount 'Windows\Setup\OpTicX'
            New-Item -ItemType Directory -Force "$ox\app" | Out-Null
            robocopy $AppDir "$ox\app" /E /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "robocopy app failed: $LASTEXITCODE" }
            Copy-Item (Join-Path $here 'first-logon.cmd') $ox
            Copy-Item (Join-Path $here 'startup.cmd') (Join-Path $mount 'ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp\OpTicX.cmd')
            Add-Type -AssemblyName System.Drawing
            $png = [Drawing.Image]::FromFile((Join-Path $here '..\..\assets\brand\png\isotype-128.png'))
            $bmp = New-Object Drawing.Bitmap 120, 120
            $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::White); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($png, 0, 0, 120, 120); $g.Dispose()
            $bmp.Save("$ox\oem-logo.bmp", [Drawing.Imaging.ImageFormat]::Bmp); $bmp.Dispose(); $png.Dispose()
            foreach ($p in $profiles.Keys) {
                Step "Entrada del perfil $($profiles[$p])"
                Set-Content -LiteralPath "$ox\profile.txt" -Value $p -Encoding ASCII
                Dism /Commit-Image /MountDir:$mount /Append
                $names += @{ Windows = $part.Windows; Name = "$($part.Label) · OpTicX $($profiles[$p])"
                             Desc = "$($part.Label) con OpTicX. Al entrar te propone el perfil $($profiles[$p]); no se aplica nada sin tu confirmación." }
            }
            Dism /Unmount-Image /MountDir:$mount /Discard

            Step "Guardando $($part.Label)"
            for ($i = 2; $i -le 1 + $profiles.Count; $i++) {   # index 1 is Microsoft's image, without OpTicX
                Dism /Export-Image /SourceImageFile:$wim /SourceIndex:$i /DestinationImageFile:$out /DestinationName:"$([IO.Path]::GetFileNameWithoutExtension($wim))-$i" /Compress:max   # unique for DISM; the real names go in below
            }
            Remove-Item -LiteralPath $wim -Force
        }
    }

    Step 'Poniendo los nombres en la lista de ediciones'
    Set-WimImageNames -Path $out -Names $names
    # The menu looks for this file before it removes an answer file left by a USB tool.
    Set-Content -LiteralPath (Join-Path $media 'sources\opticx.txt') -Value 'OpTicX' -Encoding ASCII
    # Let Setup list every entry even when the PC's firmware carries a key for one edition.
    Set-Content -LiteralPath (Join-Path $media 'sources\ei.cfg') -Value "[Channel]`r`nRetail" -Encoding ASCII

    Step 'Escribiendo la ISO (arranque UEFI y BIOS)'
    if (Test-Path $OutIso) { Remove-Item -LiteralPath $OutIso -Force }
    New-BootIso -Folder $media -Iso $OutIso -Label 'OPTICX_W11' | Out-Null
    Step ("Lista: {0} ({1:N2} GB)" -f $OutIso, ((Get-Item $OutIso).Length / 1GB))
    'OK' | Set-Content (Join-Path $Work 'done.txt')
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    if (Test-Path "$mount\Windows") { & dism.exe /Unmount-Image /MountDir:$mount /Discard | Out-Null }
    "ERROR: $($_.Exception.Message)" | Set-Content (Join-Path $Work 'done.txt')
}
finally { Stop-Transcript | Out-Null }
