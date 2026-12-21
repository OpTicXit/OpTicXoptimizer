# Renames the images of a WIM/ESD (NAME, DESCRIPTION, DISPLAYNAME, DISPLAYDESCRIPTION) by rewriting its XML block.
# The XML is not covered by the image hashes. DISM writes it last, right after the lookup table; whatever follows
# (an integrity table, or the end of an older, longer XML) is dropped.
# An entry may also carry Windows = the official <WINDOWS> block: DISM loses edition, language and build when it cannot read the image's registry.

function Read-WimXml([string]$Path) {
    $fs = [IO.File]::OpenRead($Path)
    try {
        $br = New-Object IO.BinaryReader($fs)
        if ([Text.Encoding]::ASCII.GetString($br.ReadBytes(8)) -ne "MSWIM`0`0`0") { throw "$Path is not a WIM" }
        $fs.Position = 72
        $size = $br.ReadUInt64() -band 0x00FFFFFFFFFFFFFF; $off = $br.ReadInt64()
        $fs.Position = $off
        $xml = [Text.Encoding]::Unicode.GetString($br.ReadBytes([int]$size)).TrimStart([char]0xFEFF)
        [pscustomobject]@{ Xml = [xml]$xml; Offset = $off; Size = [int64]$size; Length = $fs.Length }
    }
    finally { $fs.Close() }
}

function Set-WimImageNames {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][hashtable[]]$Names)
    $w = Read-WimXml $Path
    $images = @($w.Xml.WIM.IMAGE)
    if ($images.Count -ne $Names.Count) { throw "expected $($Names.Count) images, found $($images.Count)" }
    $fs = [IO.File]::Open($Path, 'Open', 'ReadWrite')
    try {
        $br = New-Object IO.BinaryReader($fs)
        $fs.Position = 72
        $flags = $br.ReadUInt64() -band 0xFF00000000000000   # keep the XML block's resource flags
        $fs.Position = 48
        $tabSize = $br.ReadUInt64() -band 0x00FFFFFFFFFFFFFF; $tabOff = $br.ReadInt64()
        if ($tabOff + $tabSize -ne $w.Offset) { throw "the XML block does not follow the lookup table in $Path" }
        $fs.Position = 124
        $intSize = $br.ReadUInt64() -band 0x00FFFFFFFFFFFFFF
        for ($i = 0; $i -lt $images.Count; $i++) {
            if ($Names[$i].Windows) { $images[$i].SelectSingleNode('WINDOWS').InnerXml = $Names[$i].Windows }
            if (-not $Names[$i].Name) { continue }
            foreach ($tag in 'NAME', 'DISPLAYNAME') { Set-Node $w.Xml $images[$i] $tag $Names[$i].Name }
            foreach ($tag in 'DESCRIPTION', 'DISPLAYDESCRIPTION') { Set-Node $w.Xml $images[$i] $tag $Names[$i].Desc }
        }
        $bytes = [byte[]](0xFF, 0xFE) + [Text.Encoding]::Unicode.GetBytes($w.Xml.OuterXml)
        $fs.SetLength($w.Offset)
        $fs.Position = $w.Offset
        $fs.Write($bytes, 0, $bytes.Length)
        $bw = New-Object IO.BinaryWriter($fs)
        $fs.Position = 72
        $bw.Write([uint64]$bytes.Length -bor $flags)
        $bw.Write([int64]$w.Offset)
        $bw.Write([int64]$bytes.Length)
        if ($intSize -gt 0) { $fs.Position = 124; $bw.Write([byte[]]::new(24)) }
        $bw.Flush()
    }
    finally { $fs.Close() }
}

function Set-Node([xml]$doc, $image, [string]$tag, [string]$value) {
    $n = $image.SelectSingleNode($tag)
    if (-not $n) { $n = $doc.CreateElement($tag); [void]$image.AppendChild($n) }
    $n.InnerText = $value
}

function Get-WimWindows([string]$Path, [int]$Index) {
    (Read-WimXml $Path).Xml.SelectSingleNode("/WIM/IMAGE[@INDEX='$Index']/WINDOWS").InnerXml
}
