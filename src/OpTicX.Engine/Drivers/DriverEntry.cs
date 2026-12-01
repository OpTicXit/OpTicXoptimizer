using System;

namespace OpTicX.Engine.Drivers
{
    public enum DriverStatus { InUse, Windows, OldVersion, Unused }

    public class DriverEntry
    {
        public string Name;
        public string Provider;
        public Guid ClassGuid;
        public string VersionText;
        public DateTime? Date;
        public DriverStatus Status;
        public bool CanMark;
        public bool CannotTellUse; // class whose use the registry does not show
        public string PublishedName;
        public string OriginalInf;
        public string PackageId;
        public bool IsDevice;
    }
}
