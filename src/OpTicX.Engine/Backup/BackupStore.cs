using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Backup
{
    public class BackupCorruptException : Exception
    {
        public BackupCorruptException(string message, Exception inner = null) : base(message, inner) { }
    }

    // Stores original values before a change. An unreadable file is never overwritten.
    public class BackupStore
    {
        private const int FormatVersion = 1;

        [DataContract]
        private class Document
        {
            [DataMember(Name = "formatVersion")] public int FormatVersion { get; set; }
            [DataMember(Name = "entries")] public Dictionary<string, string> Entries { get; set; }
        }

        private static readonly DataContractJsonSerializer Serializer =
            new DataContractJsonSerializer(typeof(Document), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        public const string MachineMutexName = @"Global\OpTicXoptimizer-backup";
        public const string UserMutexName = @"Local\OpTicXoptimizer-backup-user";

        public string MachineFile { get; }
        public string UserFile { get; }
        public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(30);
        private readonly Action<string> _ensureMachineDir;
        private volatile System.Diagnostics.Stopwatch _checked; // since the folder last passed

        // ensureMachineDir: called with the machine file's folder before every machine-file access (null = nothing).
        public BackupStore(string machineFile, string userFile, Action<string> ensureMachineDir = null)
        { MachineFile = machineFile; UserFile = userFile; _ensureMachineDir = ensureMachineDir; }

        public static BackupStore CreateDefault() => new BackupStore(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "backup-machine.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "backup-user.json"),
            SecureDataDirectory.Ensure);

        public bool TryGet(Scope scope, string key, out string value)
        {
            string v = null;
            var found = Locked(scope, path => Known(path).TryGetValue(key, out v), true);
            value = v;
            return found;
        }

        public void SaveIfAbsent(Scope scope, string key, string value) => Locked(scope, path =>
        {
            var entries = Load(path);
            if (entries.ContainsKey(key)) return false;
            entries[key] = value;
            Save(path, entries);
            return true;
        });

        /// <summary>Several at once, over what there was.</summary>
        public void Set(Scope scope, IEnumerable<KeyValuePair<string, string>> values) => Locked(scope, path =>
        {
            var entries = Load(path);
            foreach (var v in values) entries[v.Key] = v.Value;
            Save(path, entries);
            return true;
        });

        public void Clear(Scope scope) => Locked(scope, path =>
        {
            if (File.Exists(path)) Save(path, new Dictionary<string, string>(StringComparer.Ordinal));
            return true;
        });

        /// <summary>For notes that can be made again; an original value is never thrown away like this.</summary>
        public void Delete(Scope scope) => Locked(scope, path => { File.Delete(path); return true; });

        public IReadOnlyList<string> Keys(Scope scope, string prefix)
        {
            var result = new List<string>();
            Locked(scope, path => { foreach (var k in Load(path).Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) result.Add(k); return false; });
            return result;
        }

        public void Remove(Scope scope, string key) => Locked(scope, path =>
        {
            var entries = Load(path);
            if (!entries.Remove(key)) return false;
            Save(path, entries);
            return true;
        });

        // Each load-modify-save runs under a named mutex so two engine processes never lose each other's entries.
        private bool Locked(Scope scope, Func<string, bool> body, bool onlyLooking = false)
        {
            var name = scope == Scope.Machine ? MachineMutexName : UserMutexName;
            using (var m = new Mutex(false, name))
            {
                bool owned;
                try { owned = m.WaitOne(LockTimeout); }
                catch (AbandonedMutexException) { owned = true; } // holder died; the file itself is replaced atomically
                if (!owned) throw new TimeoutException("Another OpTicXoptimizer process holds the backup lock " + name + " for more than " + LockTimeout.TotalSeconds + " s; try again.");
                try
                {
                    var path = scope == Scope.Machine ? MachineFile : UserFile;
                    // Checking the folder reads the permissions of every file in it. Once it passes only an administrator can change that, so a run
                    // of look-ups (one per option of the catalog) shares one check for a moment; whatever writes always checks.
                    if (scope == Scope.Machine && _ensureMachineDir != null && !(onlyLooking && _checked != null && _checked.ElapsedMilliseconds < 2000))
                    {
                        _checked = null;
                        _ensureMachineDir(Path.GetDirectoryName(path));
                        _checked = System.Diagnostics.Stopwatch.StartNew();
                    }
                    return body(path);
                }
                finally { m.ReleaseMutex(); }
            }
        }

        // Only to look something up (never changed, never saved): the file is read again when it is another one. The catalog asks for every option.
        private Dictionary<string, string> Known(string path)
        {
            var f = new FileInfo(path);
            var stamp = f.Exists ? f.LastWriteTimeUtc.Ticks + "|" + f.CreationTimeUtc.Ticks + "|" + f.Length : "none";
            lock (_known)
            {
                if (_known.TryGetValue(path, out var k) && k.Key == stamp) return k.Value;
                var entries = Load(path);
                _known[path] = new KeyValuePair<string, Dictionary<string, string>>(stamp, entries);
                return entries;
            }
        }
        private readonly Dictionary<string, KeyValuePair<string, Dictionary<string, string>>> _known = new Dictionary<string, KeyValuePair<string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, string> Load(string path)
        {
            if (!File.Exists(path)) return new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                using (var fs = File.OpenRead(path))
                {
                    var doc = (Document)Serializer.ReadObject(fs);
                    if (doc == null || doc.FormatVersion != FormatVersion || doc.Entries == null)
                        throw new BackupCorruptException("Backup file has an unsupported format: " + path);
                    return new Dictionary<string, string>(doc.Entries, StringComparer.Ordinal);
                }
            }
            catch (BackupCorruptException) { throw; }
            catch (Exception e) when (e is SerializationException || e is InvalidCastException || e is ArgumentException || e is FormatException)
            {
                throw new BackupCorruptException("Backup file is unreadable: " + path, e);
            }
        }

        private void Save(string path, Dictionary<string, string> entries)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    Serializer.WriteObject(fs, new Document { FormatVersion = FormatVersion, Entries = entries });
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                lock (_known) _known.Remove(path); // our own change is seen even within the clock's last tick
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw;
            }
        }
    }
}
