using System;
using System.Globalization;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // One value under Enum\<instance>\<Subkey>; the factory creates one per matching device instance.
    public class DeviceChange : IChange
    {
        readonly DeviceSpec _spec;
        readonly string _relInstance, _path;
        readonly IRegistry _reg;
        public static RegistryValueKind KindOf(DeviceSpec d) { return d.Kind == "binary" ? RegistryValueKind.Binary : d.Kind == "string" ? RegistryValueKind.String : RegistryValueKind.DWord; }
        bool Binary { get { return _spec.Kind == "binary"; } }

        // fullInstancePath: the base key (the instance, or the driver class key for target driver).
        public DeviceChange(DeviceSpec spec, string relativeInstancePath, string fullInstancePath, IRegistry registry)
        { _spec = spec; _relInstance = relativeInstancePath; _path = string.IsNullOrEmpty(spec.Subkey) ? fullInstancePath : fullInstancePath + "\\" + spec.Subkey; _reg = registry; }

        public string Key { get { return "device:" + _relInstance + "\\" + _spec.Subkey + "\\" + _spec.Name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var v = _reg.GetValue(_path, _spec.Name);
            if (v == null) return Values.Absent;
            var kind = _reg.GetValueKind(_path, _spec.Name);
            var expected = KindOf(_spec);
            if (kind != expected)
                throw new InvalidOperationException("unexpected registry type " + kind + " for " + Key + " (catalog kind " + _spec.Kind + ")");
            if (Binary) return string.Concat(((byte[])v).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            if (expected == RegistryValueKind.String) return (string)v;
            return unchecked((uint)(int)v).ToString(CultureInfo.InvariantCulture);
        }

        public void Write(string value)
        {
            try { WriteCore(value); }
            catch (Exception e) when (!(e is ArgumentException)) { throw new InvalidOperationException("failed to write " + Key + ": " + e.Message, e); }
        }

        void WriteCore(string value)
        {
            if (value == Values.Absent) { _reg.DeleteValue(_path, _spec.Name); return; }
            if (Binary)
            {
                var bytes = new byte[value.Length / 2];
                for (var i = 0; i < bytes.Length; i++) bytes[i] = byte.Parse(value.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                _reg.SetValue(_path, _spec.Name, bytes, RegistryValueKind.Binary);
            }
            else if (KindOf(_spec) == RegistryValueKind.String) _reg.SetValue(_path, _spec.Name, value, RegistryValueKind.String); // network adapters keep their options as text
            else _reg.SetValue(_path, _spec.Name, unchecked((int)uint.Parse(value, CultureInfo.InvariantCulture)), RegistryValueKind.DWord);
        }
    }
}
