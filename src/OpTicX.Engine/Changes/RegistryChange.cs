using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        public string Key { get { return "registry:" + _spec.Path + "\\" + _spec.Name + (_spec.Part == null ? "" : "#" + _spec.Part); } }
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
            var text = Convert.ToString(v, CultureInfo.InvariantCulture);
            if (_spec.Part == null) return text;
            var mine = Parts(text).LastOrDefault(IsMine);
            return mine == null ? Values.Absent : mine.Substring(mine.IndexOf('=') + 1).Trim();
        }

        static IEnumerable<string> Parts(string text) => (text ?? "").Split(';').Where(p => p.Trim().Length > 0);
        bool IsMine(string part) => part.IndexOf('=') > 0 && string.Equals(part.Substring(0, part.IndexOf('=')).Trim(), _spec.Part, StringComparison.OrdinalIgnoreCase);

        // Keeps every other name of the list as it was; an empty list deletes the value.
        void WritePart(string value)
        {
            ReadCurrent(); // refuses a value of another registry type
            var parts = Parts(_reg.GetValue(_spec.Path, _spec.Name) as string).Where(p => !IsMine(p)).ToList();
            if (value != Values.Absent) parts.Add(_spec.Part + "=" + value);
            if (parts.Count == 0) _reg.DeleteValue(_spec.Path, _spec.Name);
            else _reg.SetValue(_spec.Path, _spec.Name, string.Concat(parts.Select(p => p + ";")), RegistryValueKind.String);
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
            if (_spec.Part != null) { WritePart(value); return; }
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
