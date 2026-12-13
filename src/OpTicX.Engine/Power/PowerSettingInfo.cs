using System.Collections.Generic;

namespace OpTicX.Engine.Power
{
    public class PowerOption { public uint Value { get; set; } public string Name { get; set; } }

    public class PowerSettingInfo
    {
        public string SubgroupGuid, SubgroupName, SettingGuid, Name, Description;
        public bool Hidden;
        public uint Ac, Dc;
        public string Scheme; // GUID of the plan Ac and Dc were read from; null = not known
        public uint? AcWindows; // plugged-in value Windows ships for its Balanced plan
        public uint? AcDefault, DcDefault; // null = unknown
        public IReadOnlyList<PowerOption> Options = new PowerOption[0]; // empty when the setting is a range
        public uint? Min, Max, Increment;
        public string Units;
    }
}
