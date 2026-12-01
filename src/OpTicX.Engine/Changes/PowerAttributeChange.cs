using System;
using System.Globalization;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // Visibility of one power setting in the Windows power options UI: bit 0x1 of its Attributes value (1 = hidden).
    public class PowerAttributeChange : IChange
    {
        readonly string _subgroup, _setting, _path;
        readonly IRegistry _reg;

        public const string Root = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\";

        public PowerAttributeChange(string subgroup, string setting, IRegistry registry)
        { _subgroup = subgroup; _setting = setting; _path = Root + subgroup + "\\" + setting; _reg = registry; }

        public string Key { get { return ("power-attr:" + _subgroup + ":" + _setting).ToLowerInvariant(); } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return "0"; } }
        // The factory visibility is unknown, so "Windows value" leaves it as is (Write(Absent) is a no-op).
        public string DefaultValue { get { return Values.Absent; } }
        public bool TargetExists() { return true; }

        int Attributes()
        {
            var v = _reg.GetValue(_path, "Attributes");
            if (v == null) return 0;
            if (!(v is int)) throw new InvalidOperationException("unexpected non-DWORD Attributes for " + Key);
            return (int)v;
        }

        public string ReadCurrent() { return (Attributes() & 1).ToString(CultureInfo.InvariantCulture); }

        public void Write(string value)
        {
            if (value == Values.Absent) return;
            try
            {
                var a = Attributes();
                _reg.SetValue(_path, "Attributes", value == "1" ? a | 1 : a & ~1, RegistryValueKind.DWord);
            }
            catch (Exception e) when (!(e is ArgumentException)) { throw new InvalidOperationException("failed to write " + Key + ": " + e.Message, e); }
        }
    }
}
