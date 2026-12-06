using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace OpTicX.Engine.Update
{
    public static class SafeZip
    {
        // Checks every entry before writing anything, so a bad archive leaves dest untouched.
        public static void Extract(string zip, string destDir)
        {
            var root = Path.GetFullPath(destDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            using (var archive = ZipFile.OpenRead(zip))
            {
                foreach (var e in archive.Entries)
                {
                    var name = e.FullName.Replace('/', '\\');
                    if (name.Length == 0 || Path.IsPathRooted(name) || name.Contains(":") || name.Split('\\').Any(p => p == ".."))
                        throw new InvalidDataException("unsafe zip entry: " + e.FullName);
                    if (!Path.GetFullPath(Path.Combine(root, name)).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("unsafe zip entry: " + e.FullName);
                }
                foreach (var e in archive.Entries)
                {
                    var path = Path.Combine(root, e.FullName.Replace('/', '\\'));
                    if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(path); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    e.ExtractToFile(path, true);
                }
            }
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var s = File.OpenRead(file))
                return string.Concat(sha.ComputeHash(s).Select(b => b.ToString("x2")));
        }
    }
}
