using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using OpTicX.Engine.Changes;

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

        public string MachineFile { get; }
        public string UserFile { get; }

        public BackupStore(string machineFile, string userFile) { MachineFile = machineFile; UserFile = userFile; }

        public static BackupStore CreateDefault() => new BackupStore(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "backup-machine.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "backup-user.json"));

        public bool TryGet(Scope scope, string key, out string value) => Load(PathOf(scope)).TryGetValue(key, out value);

        public void SaveIfAbsent(Scope scope, string key, string value)
        {
            var path = PathOf(scope);
            var entries = Load(path);
            if (entries.ContainsKey(key)) return;
            entries[key] = value;
            Save(path, entries);
        }

        public void Remove(Scope scope, string key)
        {
            var path = PathOf(scope);
            var entries = Load(path);
            if (entries.Remove(key)) Save(path, entries);
        }

        private string PathOf(Scope scope) => scope == Scope.Machine ? MachineFile : UserFile;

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

        private static void Save(string path, Dictionary<string, string> entries)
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
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw;
            }
        }
    }
}
