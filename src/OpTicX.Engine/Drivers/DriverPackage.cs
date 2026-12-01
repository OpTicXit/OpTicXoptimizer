using System;

namespace OpTicX.Engine.Drivers
{
    public class DriverPackage
    {
        public string Id;
        public string PublishedName; // "oem12.inf"; null for Windows inbox drivers
        public string OriginalInf;
        public string Provider;
        public Guid ClassGuid;
        public DateTime? Date;
        public Version Version; // null when the blob could not be read
        public bool IsThirdParty => PublishedName != null;
    }
}
