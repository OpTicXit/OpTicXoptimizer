using System;

namespace OpTicX.Engine.Drivers
{
    public class DriverDevice
    {
        public string Key; // full path of the NNNN key
        public Guid ClassGuid;
        public string Description;
        public string Provider;
        public string Version;
        public DateTime? Date;
        public string InfPath;
    }
}
