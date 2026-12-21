# Writes a bootable ISO (BIOS + UEFI, El Torito) from a folder with Windows' own IMAPI2 file system image. No extra tools.
# Dot-source it: . .\iso-writer.ps1; New-BootIso -Folder ... -Iso ... -Label ...

if (-not ('OpTicXIsoStream' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
public static class OpTicXIsoStream
{
    // PowerShell cannot hand IMAPI a SAFEARRAY of boot options; late binding with the raw COM objects can.
    public static void SetBoots(object fsi, object[] boots)
    {
        fsi.GetType().InvokeMember("BootImageOptionsArray", System.Reflection.BindingFlags.SetProperty, null, fsi, new object[] { boots });
    }

    // Copies the IMAPI result stream to a file in 1 MiB chunks.
    public static long Save(object stream, string path)
    {
        var s = (IStream)stream;
        var buf = new byte[1 << 20];
        var read = Marshal.AllocHGlobal(sizeof(int));
        long total = 0;
        try
        {
            using (var f = File.Create(path))
                while (true)
                {
                    s.Read(buf, buf.Length, read);
                    var n = Marshal.ReadInt32(read);
                    if (n <= 0) break;
                    f.Write(buf, 0, n);
                    total += n;
                }
        }
        finally { Marshal.FreeHGlobal(read); }
        return total;
    }
}
'@
}

function New-BootOption([string]$File, [int]$Platform) {
    $st = New-Object -ComObject ADODB.Stream
    $st.Open(); $st.Type = 1; $st.LoadFromFile($File)
    $bo = New-Object -ComObject IMAPI2FS.BootOptions
    $bo.AssignBootImage($st)
    $bo.PlatformId = $Platform   # 0 = BIOS (x86), 0xEF = UEFI
    $bo.Emulation = 0            # no emulation
    $bo.Manufacturer = 'OpTicX'
    $bo
}

function New-BootIso {
    param(
        [Parameter(Mandatory)][string]$Folder,
        [Parameter(Mandatory)][string]$Iso,
        [string]$Label = 'OPTICX_W11',
        [string]$BiosBoot = (Join-Path $Folder 'boot\etfsboot.com'),
        [string]$UefiBoot = (Join-Path $Folder 'efi\microsoft\boot\efisys_noprompt.bin')
    )
    $fsi = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
    $fsi.FileSystemsToCreate = 4        # UDF only, like Microsoft's own ISOs (files over 4 GB allowed)
    $fsi.UDFRevision = 0x102
    $fsi.FreeMediaBlocks = 0            # no size limit
    $fsi.VolumeName = $Label
    $fsi.Root.AddTree($Folder, $false)
    $boots = @()
    if (Test-Path $BiosBoot) { $boots += New-BootOption $BiosBoot 0 }
    if (Test-Path $UefiBoot) { $boots += New-BootOption $UefiBoot 0xEF }
    if ($boots.Count -eq 0) { throw "No boot image in $Folder" }
    [OpTicXIsoStream]::SetBoots($fsi.psobject.BaseObject, [object[]]($boots | ForEach-Object { $_.psobject.BaseObject }))
    $result = $fsi.CreateResultImage()
    [OpTicXIsoStream]::Save($result.ImageStream, $Iso)
}
