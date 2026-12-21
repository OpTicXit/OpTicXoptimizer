# Downloads the programs the welcome installs without internet, from their makers, and checks each one. Nothing is run here.
# The versions and SHA-256 come from winget's public manifests; DirectX June 2010 is checked by Microsoft's signature.
param([Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
New-Item -ItemType Directory -Force $Out | Out-Null
$vc = 'https://download.visualstudio.microsoft.com/download/pr/78d061c5-9ef3-42ab-98ed-3309d1095dc4'
$list = @(
    @{ File = 'VC_redist.x64.exe'; Url = "$vc/9C02C9ED120F671B900E6B9471D890E3B2414117A7E53F4AE2E855466FA2B7C9/VC_redist.x64.exe"; Hash = '9C02C9ED120F671B900E6B9471D890E3B2414117A7E53F4AE2E855466FA2B7C9' }
    @{ File = 'VC_redist.x86.exe'; Url = "$vc/7B0117E6E20E9E349029C000A8A2715A52CF37C15B6BB697B2908E8BC7066CDF/VC_redist.x86.exe"; Hash = '7B0117E6E20E9E349029C000A8A2715A52CF37C15B6BB697B2908E8BC7066CDF' }
    @{ File = 'directx_Jun2010_redist.exe'; Url = 'https://download.microsoft.com/download/8/4/A/84A35BF1-DAFE-4AE8-82AF-AD2AE20B6B14/directx_Jun2010_redist.exe'; Signer = 'O=Microsoft Corporation' }
    @{ File = 'winrar-es.exe'; Url = 'https://www.rarlab.com/rar/winrar-x64-730es.exe'; Hash = 'E7782F740131657D1A8B0B37C1FDAF1E669A2AC2D6AD0FBC0BA9A5091E19C6C8' }
    @{ File = 'winrar-en.exe'; Url = 'https://www.rarlab.com/rar/winrar-x64-730.exe'; Hash = 'FD96B506F92E06F5875734F7804AC8352058B892E547F6809F5C9946B83730B5' }
    @{ File = 'SteamSetup.exe'; Url = 'https://cdn.akamai.steamstatic.com/client/installer/SteamSetup.exe'; Hash = '7D3654531C32D941B8CAE81C4137FC542172BFA9635F169CB392F245A0A12BCB' }
    @{ File = 'MSIAfterburnerSetup.exe'; Inside = 'MSIAfterburnerSetup466.exe'; Url = 'https://ftp.nluug.nl/pub/games/PC/guru3d/afterburner/[Guru3D]-MSIAfterburnerSetup466Build16757.zip'; Hash = '348E9690A638D84E30E32E9C7C2DD7AAD9FD82D71ECED1942C04C4C5620B0E1E' }
)
foreach ($p in $list) {
    $to = Join-Path $Out $p.File
    if (Test-Path -LiteralPath $to) { "$($p.File): already here"; continue }
    $tmp = "$to.part"
    (New-Object Net.WebClient).DownloadFile($p.Url, $tmp)
    try {
        if ($p.Hash) { $ok = (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -eq $p.Hash }
        else {
            # Get-AuthenticodeSignature goes by the extension.
            $exe = "$tmp.exe"; Move-Item -LiteralPath $tmp $exe -Force; $tmp = $exe
            $s = Get-AuthenticodeSignature -LiteralPath $exe
            $ok = $s.Status -eq 'Valid' -and $s.SignerCertificate.Subject -like "*$($p.Signer)*"
        }
        if (-not $ok) { throw "$($p.File) is not the file expected" }
        if ($p.Inside) {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $zip = [IO.Compression.ZipFile]::OpenRead($tmp)
            try { [IO.Compression.ZipFileExtensions]::ExtractToFile(($zip.Entries | Where-Object FullName -eq $p.Inside), $to) } finally { $zip.Dispose() }
        } else { Move-Item -LiteralPath $tmp $to }
        "$($p.File): OK, {0:N1} MB" -f ((Get-Item -LiteralPath $to).Length / 1MB)
    } finally { Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue }
}
