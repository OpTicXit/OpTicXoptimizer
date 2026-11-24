using System;
using System.Globalization;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class RegistryChange : IChange
    {
        readonly RegistrySpec _spec;
        readonly IRegistry _reg;

        public RegistryChange(RegistrySpec spec, IRegistry registry) { _spec = spec; _reg = registry; }

        public string Key { get { return "registry:" + _spec.Path + "\\" + _spec.Name; } }
        public Scope Scope { get { return _spec.Path.StartsWith("HKCU\\", StringComparison.Ordinal) ? Scope.User : Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var v = _reg.GetValue(_spec.Path, _spec.Name);
            if (v == null) return Values.Absent;
            var kind = _reg.GetValueKind(_spec.Path, _spec.Name);
            if (kind != ExpectedKind)
                throw new InvalidOperationException("unexpected registry type " + kind + " for " + Key + " (catalog kind " + _spec.Kind + ")");
            if (v is int) return unchecked((uint)(int)v).ToString(CultureInfo.InvariantCulture);
            if (v is long) return unchecked((ulong)(long)v).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        RegistryValueKind ExpectedKind
        {
            get
            {
                switch (_spec.Kind)
                {
                    case "dword": return RegistryValueKind.DWord;
                    case "qword": return RegistryValueKind.QWord;
                    case "string": return RegistryValueKind.String;
                    default: throw new ArgumentException("Unknown registry kind: " + _spec.Kind);
                }
            }
        }

        public void Write(string value)
        {
            if (value == Values.Absent) { _reg.DeleteValue(_spec.Path, _spec.Name); return; }
            switch (_spec.Kind)
            {
                case "dword": _reg.SetValue(_spec.Path, _spec.Name, unchecked((int)uint.Parse(value, CultureInfo.InvariantCulture)), RegistryValueKind.DWord); break;
                case "qword": _reg.SetValue(_spec.Path, _spec.Name, unchecked((long)ulong.Parse(value, CultureInfo.InvariantCulture)), RegistryValueKind.QWord); break;
                case "string": _reg.SetValue(_spec.Path, _spec.Name, value, RegistryValueKind.String); break;
                default: throw new ArgumentException("Unknown registry kind: " + _spec.Kind);
            }
        }
    }
}
