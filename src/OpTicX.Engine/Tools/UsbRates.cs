using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    // The four builds of SweetLow's driver. All but the first change Windows' USB drivers in memory.
    public enum RateBuild { NoPatch, K1, K4, K8 }

    public class RateDevice
    {
        public string Instance, Name, Kind; // pad, mouse, keyboard
        public int Speed;                   // 1 low, 2 full, 3 high, 0 unknown
        public int Interval;                // bInterval the device asks for, 0 unknown
        public bool Xhci;                   // on Microsoft's USB 3 driver
    }

    public class RateOption { public int Hz, Interval; public RateBuild Build; }

    public enum RestartResult { Started, Failed, NeedsReboot, NotConnected }

    // The parts of Windows a test must never reach.
    public interface IUsbPorts
    {
        IReadOnlyList<RateDevice> List();
        void SetLowerFilters(string instance, string[] filters);
        RestartResult Restart(string instance);
    }

    public class UsbRateException : InvalidOperationException
    {
        public readonly string Reason, Device;
        public UsbRateException(string reason, string device = null, string detail = null) : base("usb rate: " + reason + (detail == null ? "" : " (" + detail + ")")) { Reason = reason; Device = device; }
    }

    /// <summary>The USB Hz page: how often Windows asks a mouse, pad or keyboard, with SweetLow's hidusbf filter driver.
    /// The user brings the driver; a device that keeps the filter without a working driver stops working, so the driver always goes in first and out last.</summary>
    public class UsbRates
    {
        public const string Service = "hidusbf", DeviceKey = "usbrate:", DriverKey = "usbdriver", Off = "off", None = "none";
        public const string IntegrityNeeded = "USB devices still use a driver Memory Integrity refuses";
        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\", ClassRoot = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\", ServiceKey = @"HKLM\SYSTEM\CurrentControlSet\Services\" + Service;
        const string BinPath = @"\SystemRoot\System32\drivers\hidusbf.sys";

        readonly IRegistry _reg;
        readonly ICommandRunner _run;
        readonly IUsbPorts _ports;
        readonly string _driverFile, _store;
        readonly Func<string, RateBuild?> _inspect;
        readonly Func<bool> _integrityOn;
        readonly Action<string> _ensureDir;

        // inspect: null = not a driver this page accepts. store: folder only administrators can write to.
        public UsbRates(IRegistry reg, ICommandRunner run, IUsbPorts ports, string driverFile, string store, Func<string, RateBuild?> inspect, Func<bool> integrityOn, Action<string> ensureDir)
        { _reg = reg; _run = run; _ports = ports; _driverFile = driverFile; _store = store; _inspect = inspect; _integrityOn = integrityOn; _ensureDir = ensureDir; }

        public bool IntegrityOn => _integrityOn();
        public IReadOnlyList<RateDevice> Devices() => _ports.List();
        /// <summary>Windows wants a restart before the last change counts.</summary>
        public bool NeedsReboot { get; private set; }

        // ---- the driver

        string Stored(RateBuild b) => Path.Combine(_store, b.ToString().ToLowerInvariant() + ".sys");
        public IReadOnlyList<RateBuild> Available() => ((RateBuild[])Enum.GetValues(typeof(RateBuild))).Where(b => File.Exists(Stored(b)) && _inspect(Stored(b)) == b).ToList();

        public RateBuild? Installed() => _reg.GetValue(ServiceKey, "ImagePath") != null && File.Exists(_driverFile) ? _inspect(_driverFile) : null;

        // Someone set the driver's mode by hand, or installed a build this page does not know: hands off.
        public bool Foreign => new[] { ServiceKey + @"\Parameters", @"HKLM\SYSTEM\CurrentControlSet\Control\HIDUSBF" }.Any(k => _reg.GetValue(k, "PatchUSBXHCI") != null || _reg.GetValue(k, "PatchUSBPort") != null)
            || (_reg.GetValue(ServiceKey, "ImagePath") != null && Installed() == null);

        /// <summary>Takes the builds out of the zip the user downloaded. Returns how many were accepted.</summary>
        public int Import(string zip)
        {
            _ensureDir(_store); // checked here, where nobody else can swap the file afterwards
            var temp = Path.Combine(_store, "incoming.sys");
            var found = new HashSet<RateBuild>();
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                    foreach (var e in z.Entries.Where(e => e.Name.EndsWith(".sys", StringComparison.OrdinalIgnoreCase) && e.Length > 0 && e.Length < 1 << 20).Take(64))
                    {
                        e.ExtractToFile(temp, true);
                        var b = _inspect(temp);
                        if (b == null || !found.Add(b.Value)) continue;
                        File.Copy(temp, Stored(b.Value), true);
                    }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return found.Count;
        }

        /// <summary>Where the author publishes the driver. OpTicX never carries a copy: it has no licence to share it.</summary>
        public const string DriverZip = "https://raw.githubusercontent.com/LordOfMice/hidusbf/master/hidusbf.zip";
        /// <summary>Reads DriverZip. Only the real app sets it, so a test never reaches the network.</summary>
        public Func<byte[]> Fetch { get; set; }

        /// <summary>The same checks as a file the user picks, on a copy straight from its author.</summary>
        public int Download()
        {
            var bytes = Fetch();
            _ensureDir(_store);
            var zip = Path.Combine(_store, "incoming.zip");
            try { File.WriteAllBytes(zip, bytes); return Import(zip); }
            finally { if (File.Exists(zip)) File.Delete(zip); }
        }

        int Sc(string args) => _run.Run("sc.exe", args).ExitCode;

        // 0 = it runs. Nothing gets the filter unless this worked.
        int Start() { var c = Sc("start " + Service); return c == 1056 /* already running */ ? 0 : c; }

        void Put(string file)
        {
            try { File.Copy(file, _driverFile, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new UsbRateException("in-use", null, e.Message); }
            var create = Sc("create " + Service + " type= kernel start= demand error= normal binPath= " + BinPath);
            if (create == 1073 /* already there */) create = Sc("config " + Service + " type= kernel start= demand error= normal binPath= " + BinPath);
            if (create != 0) throw new UsbRateException(create == 1072 ? "in-use" : "driver", null, "sc " + create);
            var start = Start();
            if (start != 0) throw new UsbRateException("driver", null, "sc start " + start);
        }

        void Remove()
        {
            Sc("stop " + Service);
            var c = Sc("delete " + Service);
            if (c != 0 && c != 1060 /* not there */ && c != 1072) throw new UsbRateException("driver", null, "sc delete " + c);
            try { if (File.Exists(_driverFile)) File.Delete(_driverFile); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { NeedsReboot = true; } // without its service the file does nothing
        }

        // Every filtered device lets go of the driver first and gets it back after the new one has proved it runs.
        void Swap(string build)
        {
            var users = Filtered();
            if (build == None)
            {
                if (users.Count > 0) throw new UsbRateException("still-used", users[0]);
                Remove();
                return;
            }
            var target = (RateBuild)Enum.Parse(typeof(RateBuild), build);
            if (!Available().Contains(target)) throw new UsbRateException("no-files");
            if (target != RateBuild.NoPatch && IntegrityOn) throw new UsbRateException("integrity");
            var old = Installed();
            var backup = Path.Combine(_store, "previous.sys");
            if (old != null) File.Copy(_driverFile, backup, true);
            var loose = new List<string>();
            var works = false;
            try
            {
                foreach (var u in users)
                {
                    _ports.SetLowerFilters(u, Filters(u).Where(f => !Ours(f)).ToArray());
                    loose.Add(u);
                    if (_ports.Restart(u) == RestartResult.NeedsReboot) throw new UsbRateException("in-use", u);
                }
                Sc("stop " + Service);
                Put(Stored(target));
                works = true;
            }
            catch (Exception)
            {
                // The old one back, or nothing at all.
                try { if (old == null) Remove(); else { Sc("stop " + Service); Put(backup); works = true; } }
                catch (Exception) { works = old != null && Installed() == old && Start() == 0; }
                throw;
            }
            finally
            {
                if (works) foreach (var u in loose) { _ports.SetLowerFilters(u, Filters(u).Concat(new[] { Service }).ToArray()); Note(_ports.Restart(u)); }
                if (File.Exists(backup)) File.Delete(backup);
            }
        }

        // ---- the devices

        static bool Ours(string filter) => string.Equals(filter, Service, StringComparison.OrdinalIgnoreCase);
        string[] Filters(string instance) => _reg.GetValue(EnumRoot + instance, "LowerFilters") as string[] ?? new string[0];
        string Software(string instance) => _reg.GetValue(EnumRoot + instance, "Driver") is string d && d.Length > 0 ? ClassRoot + d : null;
        void Note(RestartResult r) { if (r == RestartResult.NeedsReboot) NeedsReboot = true; }

        /// <summary>Every device with the filter, connected or not.</summary>
        public IReadOnlyList<string> Filtered()
        {
            var list = new List<string>();
            foreach (var en in _reg.GetSubKeyNames(EnumRoot.TrimEnd('\\')))
                foreach (var dev in Names(EnumRoot + en))
                    foreach (var inst in Names(EnumRoot + en + "\\" + dev))
                        if (Filters(en + "\\" + dev + "\\" + inst).Any(Ours)) list.Add(en + "\\" + dev + "\\" + inst);
            return list;
        }
        IReadOnlyList<string> Names(string path)
        {
            try { return _reg.GetSubKeyNames(path); }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException) { return new string[0]; }
        }

        string Read(string instance)
        {
            if (!Filters(instance).Any(Ours)) return Off;
            var key = Software(instance);
            return key != null && _reg.GetValue(key, "bInterval") is int i ? "on:" + i : "on";
        }

        void WriteRaw(string instance, string value)
        {
            var others = Filters(instance).Where(f => !Ours(f)).ToArray();
            var key = Software(instance);
            if (value == Off)
            {
                _ports.SetLowerFilters(instance, others);
                if (key != null) _reg.DeleteValue(key, "bInterval");
                return;
            }
            if (key == null) throw new UsbRateException("device", instance);
            if (value == "on") _reg.DeleteValue(key, "bInterval");
            else
            {
                if (!value.StartsWith("on:", StringComparison.Ordinal) || !int.TryParse(value.Substring(3), out var i) || i < 1 || i > 255) throw new ArgumentException("bad usb rate " + value);
                _reg.SetValue(key, "bInterval", i, RegistryValueKind.DWord);
            }
            if (!Filters(instance).Any(Ours)) _ports.SetLowerFilters(instance, others.Concat(new[] { Service }).ToArray());
        }

        // restart false: the caller restarts the device later, with the new driver.
        void Write(string instance, string value, bool restart)
        {
            if (value != Off && Installed() == null) throw new UsbRateException("driver", instance, "not installed");
            var before = Read(instance);
            WriteRaw(instance, value);
            if (!restart) return;
            var r = _ports.Restart(instance);
            Note(r);
            if (r != RestartResult.Failed) return;
            if (value == Off) throw new UsbRateException("not-back", instance);
            WriteRaw(instance, before);
            throw new UsbRateException(_ports.Restart(instance) == RestartResult.Failed ? "not-back" : "refused", instance);
        }

        // ---- what fits

        // Full-speed devices on a USB 3 port: the two slowest steps become the fast ones in the K4 and K8 builds.
        static int Fast(int interval, RateBuild b) => b == RateBuild.K4 ? (interval == 32 ? 2000 : interval == 16 ? 4000 : 0) : b == RateBuild.K8 ? (interval == 32 ? 4000 : interval == 16 ? 8000 : 0) : 0;

        public static int HzOf(RateDevice d, int interval, RateBuild build)
        {
            if (d.Speed >= 3) return 8000 >> (Math.Min(16, Math.Max(1, interval)) - 1);
            var fast = d.Speed == 2 && d.Xhci ? Fast(interval, build) : 0;
            if (fast > 0) return fast;
            var step = 1;
            while (step * 2 <= Math.Min(32, interval)) step *= 2;
            return 1000 / step;
        }

        /// <summary>The device's own rate, 0 when unknown.</summary>
        public static int NativeHz(RateDevice d) => d.Interval == 0 || d.Speed == 0 ? 0 : HzOf(d, d.Speed == 1 ? Math.Max(8, d.Interval) : d.Interval, RateBuild.NoPatch);

        /// <summary>The rate set now, 0 when it has no filter or keeps its own.</summary>
        public int CurrentHz(RateDevice d) { var v = Read(d.Instance); return v.StartsWith("on:", StringComparison.Ordinal) ? HzOf(d, int.Parse(v.Substring(3)), Installed() ?? RateBuild.NoPatch) : 0; }

        /// <summary>Each rate with the simplest build that gives it.</summary>
        public static IReadOnlyList<RateOption> Options(RateDevice d)
        {
            var list = new List<RateOption>();
            void Add(int hz, int interval, RateBuild b) => list.Add(new RateOption { Hz = hz, Interval = interval, Build = b });
            if (d.Speed == 3) for (var i = 1; i <= 7; i++) Add(8000 >> (i - 1), i, RateBuild.NoPatch);
            else if (d.Speed == 1 || d.Speed == 2)
            {
                if (d.Speed == 2 && d.Xhci) { Add(8000, 16, RateBuild.K8); Add(4000, 16, RateBuild.K4); Add(2000, 32, RateBuild.K4); }
                foreach (var i in new[] { 1, 2, 4, 8 }) Add(1000 / i, i, d.Speed == 1 && i < 8 ? RateBuild.K1 : RateBuild.NoPatch);
            }
            return list;
        }

        // Same rate, other build. null = that build cannot give it.
        static int? Translate(int interval, RateBuild from, RateBuild to)
        {
            if (interval != 16 && interval != 32) return interval;
            if (from == to) return interval;
            return Fast(interval, from) == 4000 && Fast(48 - interval, to) == 4000 ? 48 - interval : (int?)null;
        }

        // ---- changes, with their originals saved by the engine

        class FilterChange : IChange
        {
            readonly UsbRates _u; readonly string _id; readonly bool _restart;
            public FilterChange(UsbRates u, string id, bool restart = true) { _u = u; _id = id; _restart = restart; }
            public string Key => DeviceKey + _id;
            public Scope Scope => Scope.Machine;
            public string AppliedValue => "on";
            public string DefaultValue => Off;
            public bool TargetExists() => _u._reg.GetValue(EnumRoot + _id, "ClassGUID") != null;
            public string ReadCurrent() => _u.Read(_id);
            public void Write(string value) => _u.Write(_id, value, _restart);
        }

        class DriverChange : IChange
        {
            readonly UsbRates _u;
            public DriverChange(UsbRates u) { _u = u; }
            public string Key => DriverKey;
            public Scope Scope => Scope.Machine;
            public string AppliedValue => RateBuild.NoPatch.ToString();
            public string DefaultValue => None;
            public bool TargetExists() => true;
            public string ReadCurrent() => _u.Installed()?.ToString() ?? None;
            public void Write(string value) => _u.Swap(value);
        }

        public bool Changed(TweakEngine engine, string instance) => engine.TryGetSaved(new FilterChange(this, instance), out _);
        public bool AnyChange(TweakEngine engine) => engine.SavedKeys(Scope.Machine, DeviceKey).Count > 0 || engine.TryGetSaved(new DriverChange(this), out _);

        public void Set(TweakEngine engine, RateDevice d, int hz)
        {
            NeedsReboot = false;
            if (Foreign) throw new UsbRateException("foreign");
            var options = Options(d).Where(o => o.Hz == hz).ToList();
            if (options.Count == 0) throw new UsbRateException("device", d.Instance);
            var now = Installed();
            var others = Filtered().Where(f => !string.Equals(f, d.Instance, StringComparison.OrdinalIgnoreCase)).ToDictionary(f => f, Read);
            int? Wanted(RateBuild b) => b >= options[0].Build ? Enumerable.Range(1, 32).Where(i => HzOf(d, i, b) == hz && (d.Speed >= 3 || (i & (i - 1)) == 0)).Cast<int?>().FirstOrDefault() : null;
            int? Moved(string value, RateBuild b) => value.StartsWith("on:", StringComparison.Ordinal) ? Translate(int.Parse(value.Substring(3)), now ?? RateBuild.NoPatch, b) : 0;

            var builds = ((RateBuild[])Enum.GetValues(typeof(RateBuild))).ToList();
            // With other devices on it the driver stays as it is when it can, and never goes back to a build that gives them less.
            if (others.Count > 0 && now != null) builds = new[] { now.Value }.Concat(builds.Where(b => b != now && b != RateBuild.NoPatch)).ToList();
            var fits = builds.Where(b => Wanted(b) != null).ToList();
            var pick = fits.Where(b => others.Values.All(v => Moved(v, b) != null)).Cast<RateBuild?>().FirstOrDefault();
            if (pick == null) throw new UsbRateException("conflict", others.First(o => fits.All(b => Moved(o.Value, b) == null) || fits.Count > 0).Key);
            if (pick != RateBuild.NoPatch && IntegrityOn) throw new UsbRateException("integrity");
            if (pick != now && !Available().Contains(pick.Value)) throw new UsbRateException("no-files");

            if (pick != now)
            {
                var moved = others.Where(o => o.Value != "on" && "on:" + Moved(o.Value, pick.Value) != o.Value).ToList();
                var known = moved.ToDictionary(o => o.Key, o => Changed(engine, o.Key));
                try
                {
                    foreach (var o in moved) engine.SetValue(new FilterChange(this, o.Key, false), "on:" + Moved(o.Value, pick.Value), "usb-rate");
                    engine.SetValue(new DriverChange(this), pick.Value.ToString(), "usb-rate");
                }
                catch (Exception)
                {
                    foreach (var o in moved) { var c = new FilterChange(this, o.Key, false); if (known[o.Key]) engine.SetValue(c, o.Value, "usb-rate"); else engine.RevertValue(c, "usb-rate"); }
                    Forget(engine, new DriverChange(this));
                    throw;
                }
            }
            var change = new FilterChange(this, d.Instance);
            try { engine.SetValue(change, "on:" + Wanted(pick.Value), "usb-rate"); }
            catch (Exception) { Forget(engine, change); throw; }
        }

        // A change that failed and is back where it was leaves nothing to undo.
        static void Forget(TweakEngine engine, IChange c) { if (engine.TryGetSaved(c, out var saved) && c.ReadCurrent() == saved) engine.RevertValue(c, "usb-rate"); }

        /// <summary>One device as it was; the driver goes with the last one.</summary>
        public void Undo(TweakEngine engine, string instance)
        {
            NeedsReboot = false;
            UndoDevice(engine, instance);
            if (engine.SavedKeys(Scope.Machine, DeviceKey).Count == 0) UndoDriver(engine);
        }

        void UndoDevice(TweakEngine engine, string instance)
        {
            var c = new FilterChange(this, instance);
            // Windows forgot the device (removed in Device Manager): the filter went with it.
            if (c.TargetExists()) engine.RevertValue(c, "usb-rate"); else engine.ForgetSaved(c);
        }

        void UndoDriver(TweakEngine engine)
        {
            var c = new DriverChange(this);
            if (!engine.TryGetSaved(c, out _)) return;
            engine.RevertValue(c, "usb-rate");
        }

        /// <summary>Everything this page changed. The driver stays while any device still needs it.</summary>
        public void UndoAll(TweakEngine engine, Action<string, Exception> failed)
        {
            NeedsReboot = false;
            foreach (var key in engine.SavedKeys(Scope.Machine, DeviceKey).ToList())
                try { UndoDevice(engine, key.Substring(DeviceKey.Length)); }
                catch (Exception e) { failed(key, e); }
            if (engine.SavedKeys(Scope.Machine, DeviceKey).Count > 0) return;
            try { UndoDriver(engine); }
            catch (Exception e) { failed(DriverKey, e); }
        }

        /// <summary>Memory Integrity refuses the builds that change Windows' drivers: with it on, every filtered device would stop at the next start.</summary>
        public bool BlocksIntegrity() => Installed() is RateBuild b && b != RateBuild.NoPatch && Filtered().Count > 0;
    }
}
