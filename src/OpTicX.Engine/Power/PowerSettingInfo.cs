using System.Collections.Generic;

namespace OpTicX.Engine.Power
{
    public class PowerOption { public uint Value { get; set; } public string Name { get; set; } }

    public class PowerSettingInfo
    {
        public string SubgroupGuid, SubgroupName, SettingGuid, Name, Description;
        public bool Hidden;
        public uint Ac, Dc;
        public uint? AcDefault, DcDefault; // null = unknown
        public IReadOnlyList<PowerOption> Options = new PowerOption[0]; // empty when the setting is a range
        public uint? Min, Max, Increment;
        public string Units;
    }
}
