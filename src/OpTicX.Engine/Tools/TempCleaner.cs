using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpTicX.Engine.Tools
{
    public class CleanResult { public int Files; public long Bytes; public int Skipped; }

    public interface ITempCleaner { CleanResult Scan(); CleanResult Clean(); }

    /// <summary>Temporary files older than a day in the temp folders. Never follows junctions or links out of them.</summary>
    public class TempCleaner : ITempCleaner
    {
        readonly IReadOnlyList<string> folders;
        readonly TimeSpan minAge;
        readonly Func<DateTime> now;
        readonly string pattern; // null = every file, subfolders too; a pattern only looks in the folder itself

        public TempCleaner(IEnumerable<string> folders, TimeSpan? minAge = null, Func<DateTime> now = null, string pattern = null)
        {
            this.folders = folders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => Path.GetFullPath(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            this.pattern = pattern;
            this.minAge = minAge ?? TimeSpan.FromDays(1);
            this.now = now ?? (() => DateTime.UtcNow);
        }

        public static IEnumerable<string> DefaultFolders()
        {
            yield return Path.GetTempPath();
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(win)) yield return Path.Combine(win, "Temp");
        }

        public CleanResult Scan() => Walk(false);
        public CleanResult Clean() => Walk(true);

        CleanResult Walk(bool delete)
        {
            var r = new CleanResult();
            foreach (var f in folders) if (Directory.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0) Visit(new DirectoryInfo(f), delete, r, true);
            return r;
        }

        void Visit(DirectoryInfo dir, bool delete, CleanResult r, bool root)
        {
            FileInfo[] files; DirectoryInfo[] subs;
            try { files = pattern == null ? dir.GetFiles() : dir.GetFiles(pattern); subs = pattern == null ? dir.GetDirectories() : new DirectoryInfo[0]; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return; }
            var cutoff = now() - minAge;
            foreach (var file in files)
            {
                if (file.LastWriteTimeUtc > cutoff) continue;
                long len; try { len = file.Length; } catch (IOException) { continue; }
                if (!delete) { r.Files++; r.Bytes += len; continue; }
                try
                {
                    if ((file.Attributes & FileAttributes.ReadOnly) != 0) file.Attributes &= ~FileAttributes.ReadOnly;
                    file.Delete(); r.Files++; r.Bytes += len;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { r.Skipped++; } // in use
            }
            foreach (var sub in subs)
            {
                if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue; // a junction can point anywhere
                Visit(sub, delete, r, false);
                if (delete) try { if (!sub.EnumerateFileSystemInfos().Any()) sub.Delete(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }
    }
}
