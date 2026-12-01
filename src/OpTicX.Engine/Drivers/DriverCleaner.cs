using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using OpTicX.Engine.SystemAccess;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Drivers
{
    public enum DriverRemoval { Removed, NoSpace, ExportFailed, DeleteFailed, Invalid, BackupExists }

    public class DriverRemovalResult
    {
        public bool RestorePointCreated;
        public IReadOnlyList<KeyValuePair<DriverEntry, DriverRemoval>> Items;
    }

    public class DriverCleaner
    {
        public static readonly string DefaultBackupRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "driver-backups");

        const RegexOptions Opt = RegexOptions.CultureInvariant;
        static readonly Regex PublishedRx = new Regex(@"\Aoem[0-9]{1,5}\.inf\z", Opt | RegexOptions.IgnoreCase);
        static readonly Regex PackageRx = new Regex(@"\A[A-Za-z0-9_.\-]{1,200}\z", Opt);
        static readonly Regex InfRx = new Regex(@"\A[A-Za-z0-9_.\-]{1,100}\.inf\z", Opt);
        const string YmlName = "backup.yml";

        readonly ICommandRunner _cmd;
        readonly string _root;
        readonly Func<string, Action<string>, bool> _restorePoint;
        readonly Action<string> _log;
        readonly Func<string, long> _folderSize;
        readonly Func<long> _freeBytes;
        readonly Action<string> _ensureDir;

        public DriverCleaner(ICommandRunner commands, string backupRoot, Func<string, Action<string>, bool> createRestorePoint,
            Action<string> log, Func<string, long> folderSize = null, Func<long> freeBytes = null, Action<string> ensureDir = null)
        {
            _cmd = commands; _root = backupRoot; _restorePoint = createRestorePoint; _log = log ?? (s => { });
            _folderSize = folderSize ?? DefaultFolderSize;
            _freeBytes = freeBytes ?? DefaultFreeBytes;
            _ensureDir = ensureDir ?? (_ => SecureDataDirectory.Ensure(_root));
        }

        static string Pnputil => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe");

        static long DefaultFolderSize(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            long n = 0;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                try { n += new FileInfo(f).Length; } catch (IOException) { }
            return n;
        }

        static long DefaultFreeBytes() =>
            new DriveInfo(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows))).AvailableFreeSpace;

        static bool Ok(int code) => code == 0 || code == 3010;

        static bool IsBackupId(string id) => id != null && PackageRx.IsMatch(id) && !id.Contains("..") && id != ".";

        static bool IsValid(DriverEntry e) =>
            e != null && e.CanMark
            && e.PublishedName != null && PublishedRx.IsMatch(e.PublishedName)
            && IsBackupId(e.PackageId)
            && e.OriginalInf != null && InfRx.IsMatch(e.OriginalInf);

        public DriverRemovalResult Remove(IReadOnlyList<DriverEntry> entries, Func<Guid, string> className, Action<int, int> progress = null)
        {
            var items = new List<KeyValuePair<DriverEntry, DriverRemoval>>();
            var result = new DriverRemovalResult { Items = items };
            if (entries == null || entries.Count == 0) return result;

            // No restore point when nothing in the batch can be removed.
            bool anyValid = false;
            foreach (var e in entries) anyValid |= IsValid(e);
            if (anyValid) result.RestorePointCreated = _restorePoint("OpTicXoptimizer: borrar drivers", _log);
            for (int i = 0; i < entries.Count; i++)
            {
                items.Add(new KeyValuePair<DriverEntry, DriverRemoval>(entries[i], RemoveOne(entries[i], className)));
                progress?.Invoke(i + 1, entries.Count);
            }
            return result;
        }

        DriverRemoval RemoveOne(DriverEntry e, Func<Guid, string> className)
        {
            if (!IsValid(e)) { _log("Driver removal refused (invalid entry): " + (e == null ? "null" : e.PublishedName)); return DriverRemoval.Invalid; }

            var store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "DriverStore", "FileRepository", e.PackageId);
            try
            {
                if (_freeBytes() < _folderSize(store) + (1L << 30)) { _log("Driver " + e.PublishedName + " skipped: not enough free space"); return DriverRemoval.NoSpace; }
            }
            catch (Exception ex) { _log("Driver " + e.PublishedName + " skipped: could not check free space: " + ex.Message); return DriverRemoval.NoSpace; }

            var folder = Path.Combine(_root, e.PackageId);
            try
            {
                _ensureDir(_root);
                if (Directory.Exists(folder))
                {
                    // Never reuse or delete a real backup of the same package (e.g. after a restore).
                    if (ReadCard(folder) != null) { _log("Driver " + e.PublishedName + " not removed: a backup already exists (" + e.PackageId + ")"); return DriverRemoval.BackupExists; }
                    // No valid card: an orphan left by an interrupted run, never listed, so clear it.
                    if (!IsDirectChild(folder)) { _log("Driver " + e.PublishedName + " export refused: orphan folder outside backup root"); return DriverRemoval.ExportFailed; }
                    _log("Driver " + e.PublishedName + ": deleting orphan backup folder " + e.PackageId);
                    DeleteFolder(folder);
                    if (Directory.Exists(folder)) return DriverRemoval.ExportFailed;
                }
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex) { _log("Driver " + e.PublishedName + " export failed: " + ex.Message); return DriverRemoval.ExportFailed; }

            CommandResult export;
            try { export = _cmd.Run(Pnputil, "/export-driver " + e.PublishedName + " \"" + folder + "\""); }
            catch (Exception ex)
            {
                _log("pnputil /export-driver " + e.PublishedName + " (package " + e.PackageId + ") threw: " + ex.Message);
                DeleteFolder(folder); // only the folder this run created
                return DriverRemoval.ExportFailed;
            }
            _log("pnputil /export-driver " + e.PublishedName + " (package " + e.PackageId + ") exit " + export.ExitCode);
            bool infThere = File.Exists(Path.Combine(folder, e.OriginalInf));
            if (!Ok(export.ExitCode) || !infThere)
            {
                if (Ok(export.ExitCode)) _log("pnputil /export-driver " + e.PublishedName + ": export ok but " + e.OriginalInf + " not found in backup folder");
                DeleteFolder(folder);
                return DriverRemoval.ExportFailed;
            }

            try
            {
                var card = new DriverBackup
                {
                    PackageId = e.PackageId, Name = e.Name, Provider = e.Provider, VersionText = e.VersionText, Date = e.Date,
                    ClassName = className == null ? null : className(e.ClassGuid),
                    PublishedName = e.PublishedName, OriginalInf = e.OriginalInf, BackupDate = DateTime.Now
                };
                File.WriteAllText(Path.Combine(folder, YmlName), new SerializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build().Serialize(card));
            }
            catch (Exception ex)
            {
                _log("Driver " + e.PublishedName + " backup card failed, nothing deleted: " + ex.Message);
                DeleteFolder(folder);
                return DriverRemoval.ExportFailed;
            }

            CommandResult del;
            try { del = _cmd.Run(Pnputil, "/delete-driver " + e.PublishedName); }
            catch (Exception ex)
            {
                // Outcome unknown: the driver may be gone, so the backup stays.
                _log("pnputil /delete-driver " + e.PublishedName + " (package " + e.PackageId + ") threw, backup kept: " + ex.Message);
                return DriverRemoval.DeleteFailed;
            }
            _log("pnputil /delete-driver " + e.PublishedName + " (package " + e.PackageId + ") exit " + del.ExitCode);
            if (!Ok(del.ExitCode)) { DeleteFolder(folder); return DriverRemoval.DeleteFailed; }
            return DriverRemoval.Removed;
        }

        void DeleteFolder(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception ex) { _log("Could not delete backup folder " + folder + ": " + ex.Message); }
        }

        public IReadOnlyList<DriverBackup> ListBackups()
        {
            var list = new List<DriverBackup>();
            if (!Ensure()) return list;
            if (!Directory.Exists(_root)) return list;
            foreach (var dir in Directory.GetDirectories(_root))
            {
                var b = ReadCard(dir);
                if (b == null) continue;
                try { b.SizeBytes = _folderSize(dir); } catch (Exception) { continue; /* unreadable folder: ignore it */ }
                list.Add(b);
            }
            return list;
        }

        // The folder's backup card, or null when it is missing, unreadable or does not belong to the folder.
        static DriverBackup ReadCard(string dir)
        {
            try
            {
                var yml = Path.Combine(dir, YmlName);
                if (!File.Exists(yml)) return null;
                var b = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).IgnoreUnmatchedProperties().Build()
                    .Deserialize<DriverBackup>(File.ReadAllText(yml));
                var id = Path.GetFileName(dir);
                // The card must belong to its own folder and carry a safe INF name.
                if (b == null || b.PackageId != id || !IsBackupId(id) || b.OriginalInf == null || !InfRx.IsMatch(b.OriginalInf)) return null;
                b.Folder = dir;
                return b;
            }
            catch (Exception) { return null; /* unreadable card */ }
        }

        public bool Restore(DriverBackup backup)
        {
            if (backup == null || !IsDirectChild(backup.Folder) || backup.OriginalInf == null || !InfRx.IsMatch(backup.OriginalInf))
            { _log("Driver restore refused (invalid backup)"); return false; }
            if (!Ensure()) return false;
            var r = _cmd.Run(Pnputil, "/add-driver \"" + Path.Combine(backup.Folder, backup.OriginalInf) + "\"");
            _log("pnputil /add-driver " + backup.OriginalInf + " (package " + backup.PackageId + ") exit " + r.ExitCode);
            return Ok(r.ExitCode);
        }

        public void DeleteBackup(DriverBackup backup)
        {
            if (backup == null || !IsDirectChild(backup.Folder)) { _log("Backup delete refused (outside backup folder)"); return; }
            if (!Ensure()) return;
            DeleteFolder(backup.Folder);
            _log("Deleted driver backup " + Path.GetFileName(backup.Folder));
        }

        // Secure the backup root before reading or acting on anything inside it.
        bool Ensure()
        {
            try { _ensureDir(_root); return true; }
            catch (Exception ex) { _log("Backup folder is not safe to use: " + ex.Message); return false; }
        }

        bool IsDirectChild(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            var full = Path.GetFullPath(folder).TrimEnd('\\');
            var parent = Path.GetDirectoryName(full);
            return parent != null
                && string.Equals(parent.TrimEnd('\\'), Path.GetFullPath(_root).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                && IsBackupId(Path.GetFileName(full));
        }
    }
}
