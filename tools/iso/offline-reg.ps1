# Edits a registry hive file with Windows' offreg.dll, without loading it into the running system
# ("reg load" can fail on some PCs). Reads and writes DWORDs only.
if (-not ('OpTicXHive' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class OpTicXHive
{
    const string Dll = "offreg.dll";
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int OROpenHive(string file, out IntPtr hive);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int ORSaveHive(IntPtr hive, string file, int major, int minor);
    [DllImport(Dll)] static extern int ORCloseHive(IntPtr hive);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int ORCreateKey(IntPtr hive, string key, string cls, int options, IntPtr sd, out IntPtr result, out int disposition);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int OROpenKey(IntPtr hive, string key, out IntPtr result);
    [DllImport(Dll)] static extern int ORCloseKey(IntPtr key);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int ORSetValue(IntPtr key, string name, int type, ref int data, int size);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int ORGetValue(IntPtr key, string sub, string name, out int type, out int data, ref int size);
    static void Check(int rc) { if (rc != 0) throw new Win32Exception(rc); }

    // Writes the changed hive to a new file; the source stays as it was.
    public static void SetDwords(string file, string saveAs, string key, string[] names, int value)
    {
        IntPtr hive, k; int d;
        Check(OROpenHive(file, out hive));
        try
        {
            Check(ORCreateKey(hive, key, null, 0, IntPtr.Zero, out k, out d));
            try { foreach (var n in names) Check(ORSetValue(k, n, 4, ref value, 4)); }
            finally { ORCloseKey(k); }
            Check(ORSaveHive(hive, saveAs, 10, 0));
        }
        finally { ORCloseHive(hive); }
    }

    public static int GetDword(string file, string key, string name)
    {
        IntPtr hive, k; int type, data, size = 4;
        Check(OROpenHive(file, out hive));
        try
        {
            Check(OROpenKey(hive, key, out k));
            try { Check(ORGetValue(k, null, name, out type, out data, ref size)); return data; }
            finally { ORCloseKey(k); }
        }
        finally { ORCloseHive(hive); }
    }
}
'@
}

# Sets the DWORDs to 1 in the hive file and reads them back before replacing it.
function Set-HiveOnes([string]$File, [string]$Key, [string[]]$Names) {
    $copy = Join-Path $env:TEMP ('opticx-hive-' + [guid]::NewGuid().ToString('N')); $new = "$copy.new"
    try {
        Copy-Item -LiteralPath $File $copy -Force
        [OpTicXHive]::SetDwords($copy, $new, $Key, $Names, 1)
        foreach ($n in $Names) { if ([OpTicXHive]::GetDword($new, $Key, $n) -ne 1) { throw "$n was not saved" } }
        # In place, so the file keeps its permissions and attributes.
        $bytes = [IO.File]::ReadAllBytes($new); $fs = [IO.File]::Open($File, 'Open', 'Write')
        try { $fs.Write($bytes, 0, $bytes.Length); $fs.SetLength($bytes.Length) } finally { $fs.Close() }
    }
    finally { Remove-Item -LiteralPath $copy, $new -Force -ErrorAction SilentlyContinue }
}
