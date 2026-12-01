using System;
using YamlDotNet.Serialization;

namespace OpTicX.Engine.Drivers
{
    // Stored as backup.yml in the backup folder; SizeBytes and Folder are computed when read.
    public class DriverBackup
    {
        public string PackageId { get; set; }
        public string Name { get; set; }
        public string Provider { get; set; }
        public string VersionText { get; set; }
        public DateTime? Date { get; set; }
        public string ClassName { get; set; }
        public string PublishedName { get; set; }
        public string OriginalInf { get; set; }
        public DateTime BackupDate { get; set; }
        [YamlIgnore] public long SizeBytes { get; set; }
        [YamlIgnore] public string Folder { get; set; }
    }
}
