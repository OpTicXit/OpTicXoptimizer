using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    /// <summary>A change Windows itself may already bring made: then there is nothing to apply or undo.</summary>
    public interface IFromWindows { bool FromWindows { get; } }

    public class FeatureState
    {
        public const int Off = 1, On = 2;
        /// <summary>Who decided: 8 = the user, 15 = fixed inside Windows, which no user choice beats.</summary>
        public const int User = 8, Fixed = 15;
        public int Priority { get; set; }
        public int Enabled { get; set; }
    }

    public interface IFeatureStore
    {
        /// <summary>What Windows is using now; null = this Windows does not know the feature.</summary>
        FeatureState Query(uint id);
    }

    public class WindowsFeatureStore : IFeatureStore
    {
        const int NotFound = unchecked((int)0xC0000225);

        [StructLayout(LayoutKind.Sequential)]
        struct Config { public uint Id, State, Payload; }

        [DllImport("ntdll.dll")]
        static extern int RtlQueryFeatureConfiguration(uint id, int type, ref ulong stamp, out Config config);

        public FeatureState Query(uint id)
        {
            ulong stamp = 0; int r; Config c;
            try { r = RtlQueryFeatureConfiguration(id, 1, ref stamp, out c); }
            catch (EntryPointNotFoundException) { return null; } // older Windows
            if (r == NotFound) return null;
            if (r != 0) throw new InvalidOperationException("cannot read Windows feature " + id + " (0x" + r.ToString("X8") + ")");
            return new FeatureState { Priority = (int)(c.State & 15), Enabled = (int)((c.State >> 4) & 3) };
        }
    }

    /// <summary>
    /// Turns on a feature Windows ships but switches on little by little. It writes the user's own choice in the registry, read at the next start;
    /// undoing deletes only that choice, so Microsoft decides again.
    /// </summary>
    public class FeatureChange : IChange, IFromWindows
    {
        public const string Root = @"HKLM\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\";
        const string State = "EnabledState", Options = "EnabledStateOptions";
        public const string On = "on", Off = "off";
        readonly uint _id;
        readonly IRegistry _reg;
        readonly IFeatureStore _store;

        public FeatureChange(FeatureSpec spec, IRegistry reg, IFeatureStore store) { _id = spec.Id; _reg = reg; _store = store; }

        public string Key => "feature:" + _id.ToString(CultureInfo.InvariantCulture);
        public Scope Scope => Scope.Machine;
        public string AppliedValue => On;
        public string DefaultValue => Values.Absent;
        string Path => Root + StoredId(_id).ToString(CultureInfo.InvariantCulture);

        /// <summary>The name Windows gives the feature's key: the number scrambled, never as it is.</summary>
        public static uint StoredId(uint id)
        {
            var x = Swap(id ^ 0x74161A4E) ^ 0x8FB23D4F;
            return ((x << 1) | (x >> 31)) ^ 0x833EA8FF;
        }
        static uint Swap(uint x) => (x >> 24) | ((x >> 8) & 0xFF00) | ((x << 8) & 0xFF0000) | (x << 24);

        int? Chosen() => _reg.GetValue(Path, State) as int?;

        // Unknown to this Windows, or fixed off inside it: a choice of ours would do nothing.
        public bool TargetExists()
        {
            if (Chosen() != null) return true;
            var s = _store?.Query(_id);
            return s != null && !(s.Priority == FeatureState.Fixed && s.Enabled != FeatureState.On);
        }

        public bool FromWindows
        {
            get
            {
                if (Chosen() != null) return false;
                var s = _store?.Query(_id);
                // The user's priority with no choice saved = one just undone, still in use until the restart.
                return s != null && s.Enabled == FeatureState.On && s.Priority != FeatureState.User;
            }
        }

        public string ReadCurrent()
        {
            var c = Chosen();
            if (c != null) return c == FeatureState.On ? On : c == FeatureState.Off ? Off : Values.Absent;
            return FromWindows ? On : Values.Absent;
        }

        public void Write(string value)
        {
            try
            {
                if (value == Values.Absent) { _reg.DeleteKey(Path); return; }
                if (value != On && value != Off) throw new ArgumentException("bad feature value '" + value + "'");
                _reg.SetValue(Path, State, value == On ? FeatureState.On : FeatureState.Off, RegistryValueKind.DWord);
                _reg.SetValue(Path, Options, 0, RegistryValueKind.DWord);
            }
            catch (Exception e) when (!(e is ArgumentException)) { throw new InvalidOperationException("failed to write " + Key + ": " + e.Message, e); }
        }
    }
}
