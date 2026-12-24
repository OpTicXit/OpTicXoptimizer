using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class ChangeFactory
    {
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;
        readonly ITaskScheduler _sched;

        readonly ICommandRunner _trustedRunner;
        readonly Func<IEnumerable<string>> _presentInterfaces;
        readonly Lazy<CpuCore> _otherCore;

        // trustedRunner runs services marked trusted-installer; null falls back to the normal runner.
        // presentInterfaces: GUIDs of the adapters Windows has now; null = NetworkInterface.GetAllNetworkInterfaces().
        // cores: null = this PC's.
        public ChangeFactory(IRegistry registry, ICommandRunner runner, ITaskScheduler scheduler, ICommandRunner trustedRunner = null, Func<IEnumerable<string>> presentInterfaces = null, Func<IReadOnlyList<CpuCore>> cores = null)
        {
            _otherCore = new Lazy<CpuCore>(() => CpuTopology.Best((cores ?? CpuTopology.Read)()));
            _reg = registry; _runner = runner; _sched = scheduler; _trustedRunner = trustedRunner;
            _presentInterfaces = presentInterfaces ?? (() => System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Select(n => n.Id));
        }

        // Null = not on this PC. Only the real app sets them, so a test never reaches the driver or Discord.
        public INvidiaDriver Nvidia { get; set; }
        public IFeatureStore Features { get; set; }
        public string DiscordFile { get; set; }
        public Func<bool> DiscordRunning { get; set; }
        public Func<int> DisplayHz { get; set; }
        public OpTicX.Engine.Tools.IStartupItems Startup { get; set; }

        IEnumerable<IChange> ExpandNvidia(NvidiaSettingSpec s)
        {
            var applied = s.Applied;
            if (applied == NvidiaSettingChange.BelowHz)
            {
                int hz; try { hz = DisplayHz?.Invoke() ?? 0; } catch (Exception) { hz = 0; }
                if (hz < 33) yield break; // no screen to go by
                applied = (hz - 3).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            yield return new NvidiaSettingChange(s, Nvidia, applied);
        }

        public IReadOnlyList<IChange> Create(TweakDefinition t)
        {
            var list = new List<IChange>();
            var gone = new List<IChange>(); // optional parts this PC does not have
            // With a single core there is no other one to move to: the whole tweak is not compatible.
            if (t.Changes != null && t.Changes.Any(c => c.Device?.Applied == OtherCore) && _otherCore.Value == null) return list;
            foreach (var c in t.Changes ?? new List<ChangeSpec>())
            {
                if (c.Registry != null) list.Add(new RegistryChange(c.Registry, _reg));
                else if (c.Service != null) { var s = new ServiceChange(c.Service, _reg, (c.Service.TrustedInstaller && _trustedRunner != null) ? _trustedRunner : _runner); (!c.Service.Optional || s.TargetExists() ? list : gone).Add(s); }
                else if (c.Task != null && c.Task.Path.EndsWith("*"))
                    foreach (var p in (_sched as ITaskNames)?.StartingWith(c.Task.Path.TrimEnd('*')) ?? new string[0])
                        list.Add(new TaskChange(new TaskSpec { Path = p, Applied = c.Task.Applied, Default = c.Task.Default }, _sched));
                else if (c.Task != null) (!c.Task.Optional || _sched.IsEnabled(c.Task.Path) != null ? list : gone).Add(new TaskChange(c.Task, _sched));
                else if (c.Bcd != null) list.Add(new BcdChange(c.Bcd, _runner));
                else if (c.PowerScheme != null) list.Add(new PowerSchemeChange(c.PowerScheme, _runner));
                else if (c.PowerSetting != null) { var p = new PowerSettingChange(c.PowerSetting, _runner); if (!c.PowerSetting.Optional || p.Readable()) list.Add(p); }
                else if (c.Appx != null) list.Add(new AppxChange(c.Appx, _runner));
                else if (c.DefenderExclusion != null) list.Add(new DefenderExclusionChange(c.DefenderExclusion, _runner));
                else if (c.Device != null) list.AddRange(ExpandDevice(c.Device));
                else if (c.PowerAttributes != null) list.AddRange(ExpandPowerAttributes());
                else if (c.ReservedStorage != null) list.Add(new ReservedStorageChange(c.ReservedStorage, _runner));
                else if (c.OptionalFeature != null) list.Add(new OptionalFeatureChange(c.OptionalFeature, _runner));
                else if (c.Feature != null) list.Add(new FeatureChange(c.Feature, _reg, Features));
                else if (c.StartupItem != null) list.Add(new StartupItemChange(c.StartupItem, Startup));
                else if (c.PnpDevice != null) list.AddRange(ExpandPnpDevice(c.PnpDevice));
                else if (c.TcpipInterface != null) list.AddRange(Interfaces().Select(g => new RegistryChange(new RegistrySpec
                    { Path = DnsChange.InterfacesRoot + "\\" + g, Name = c.TcpipInterface.Name, Kind = c.TcpipInterface.Kind, Applied = c.TcpipInterface.Applied, Default = c.TcpipInterface.Default }, _reg)));
                else if (c.TcpGlobal != null) list.Add(new TcpGlobalChange(c.TcpGlobal, _runner));
                else if (c.Mmagent != null) list.Add(new MemoryCompressionChange(_runner, c.Mmagent));
                else if (c.NvidiaSetting != null) list.AddRange(ExpandNvidia(c.NvidiaSetting));
                else if (c.DiscordAcceleration != null) list.Add(new DiscordSettingChange(DiscordFile, DiscordRunning));
                else if (c.Dns != null) list.AddRange(ExpandDns(c.Dns));
                else throw new InvalidOperationException("ChangeSpec in tweak " + t.Id + " has no spec set");
            }
            // None of its parts is here: they say so, instead of an option that looks made for another PC.
            return list.Count > 0 ? list : gone;
        }

        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
        // Applied value of a device mask: the best core that is not core 0, worked out on each PC.
        public const string OtherCore = "other-core";
        const string ClassRoot = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\";

        // Instances are read at resolve time; a device added later is simply not part of the tweak until the next resolve.
        static bool Unreadable(Exception e) { return e is System.Security.SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException; }

        // A denied key yields no children instead of aborting the enumeration.
        IReadOnlyList<string> SafeSubKeys(string path)
        {
            try { return _reg.GetSubKeyNames(path); }
            catch (Exception e) when (Unreadable(e)) { return new string[0]; }
        }

        // Depth 2 only: DefaultPowerSchemeValues / PossibleValues live one level deeper.
        IEnumerable<IChange> ExpandPowerAttributes()
        {
            var root = PowerAttributeChange.Root.TrimEnd('\\');
            foreach (var g in SafeSubKeys(root).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                foreach (var s in SafeSubKeys(root + "\\" + g).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    // Left out when unreadable or Attributes is not a DWORD, so one odd key cannot break Detect or lose data.
                    try
                    {
                        var p = root + "\\" + g + "\\" + s;
                        if (_reg.GetValue(p, "Attributes") != null && _reg.GetValueKind(p, "Attributes") != RegistryValueKind.DWord) continue;
                    }
                    catch (Exception e) when (Unreadable(e)) { continue; }
                    yield return new PowerAttributeChange(g, s, _reg);
                }
        }

        // Tcpip interface keys that hold an IPv4 address (DHCP or static), sorted; unreadable keys are skipped.
        IEnumerable<string> Interfaces()
        {
            var found = new List<string>();
            // Keys of removed adapters (old dongles, VPNs) stay behind with their cached address; netsh fails on them.
            var present = new HashSet<string>(_presentInterfaces(), StringComparer.OrdinalIgnoreCase);
            foreach (var g in SafeSubKeys(DnsChange.InterfacesRoot))
            {
                if (!present.Contains(g)) continue;
                try
                {
                    var p = DnsChange.InterfacesRoot + "\\" + g;
                    var dhcp = _reg.GetValue(p, "DhcpIPAddress") as string;
                    var fixedIps = _reg.GetValue(p, "IPAddress") as string[];
                    if (HasIp(dhcp) || (fixedIps != null && fixedIps.Any(HasIp))) found.Add(g);
                }
                catch (Exception e) when (Unreadable(e)) { }
            }
            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        static bool HasIp(string ip) { return !string.IsNullOrWhiteSpace(ip) && ip.Trim() != "0.0.0.0"; }

        // Only interfaces netsh can name (they have a connection name).
        IEnumerable<IChange> ExpandDns(DnsSpec d)
        {
            foreach (var g in Interfaces())
            {
                string name = null;
                try { name = _reg.GetValue(DnsChange.ConnectionRoot + "\\" + g + "\\Connection", "Name") as string; }
                catch (Exception e) when (Unreadable(e)) { }
                if (!string.IsNullOrWhiteSpace(name) && name.IndexOf('"') < 0) yield return new DnsChange(g, name, d.Servers, _reg, _runner);
            }
        }

        IEnumerable<IChange> ExpandPnpDevice(PnpDeviceSpec d)
        {
            var ids = new List<string>();
            foreach (var en in SafeSubKeys(EnumRoot.TrimEnd('\\')))
                foreach (var dev in SafeSubKeys(EnumRoot + en))
                    foreach (var inst in SafeSubKeys(EnumRoot + en + "\\" + dev))
                    {
                        var path = en + "\\" + dev + "\\" + inst;
                        try
                        {
                            var hw = _reg.GetValue(EnumRoot + path, "HardwareID") as string[];
                            if (hw != null && hw.Any(h => d.HardwareIds.Any(w => h.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))) ids.Add(path);
                        }
                        catch (Exception e) when (Unreadable(e)) { }
                    }
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids.Select(i => new PnpDeviceChange(i, _reg, _runner));
        }

        IEnumerable<IChange> ExpandDevice(DeviceSpec d)
        {
            if (d.Applied == OtherCore)
                d = new DeviceSpec { Enumerator = d.Enumerator, Services = d.Services, ClassGuid = d.ClassGuid, Target = d.Target, Subkey = d.Subkey, Name = d.Name, Kind = d.Kind, Default = d.Default, OnlyIfPresent = d.OnlyIfPresent, Applied = CpuTopology.Mask(_otherCore.Value.First) };
            var rel = new List<KeyValuePair<string, string>>();
            var want = DeviceChange.KindOf(d);
            foreach (var dev in SafeSubKeys(EnumRoot + d.Enumerator))
                foreach (var inst in SafeSubKeys(EnumRoot + d.Enumerator + "\\" + dev))
                {
                    var path = d.Enumerator + "\\" + dev + "\\" + inst;
                    try
                    {
                        var svc = _reg.GetValue(EnumRoot + path, "Service") as string;
                        if (d.ClassGuid != null)
                        { if (!string.Equals(_reg.GetValue(EnumRoot + path, "ClassGUID") as string, d.ClassGuid, StringComparison.OrdinalIgnoreCase)) continue; }
                        else if (svc == null || !d.Services.Any(s => string.Equals(s, svc, StringComparison.OrdinalIgnoreCase))) continue;
                        var bas = EnumRoot + path;
                        if (d.Target == "driver")
                        {
                            var drv = _reg.GetValue(bas, "Driver") as string;
                            if (string.IsNullOrEmpty(drv)) continue;
                            bas = ClassRoot + drv;
                        }
                        // Odd instances (wrong value type) are left out so one cannot break Detect for the rest.
                        var target = string.IsNullOrEmpty(d.Subkey) ? bas : bas + "\\" + d.Subkey;
                        if (d.OnlyIfPresent && _reg.GetValue(target, d.Name) == null) continue;
                        if (_reg.GetValue(target, d.Name) != null && _reg.GetValueKind(target, d.Name) != want) continue;
                        rel.Add(new KeyValuePair<string, string>(path, bas));
                    }
                    catch (Exception e) when (Unreadable(e)) { }
                }
            rel.Sort((x, y) => StringComparer.OrdinalIgnoreCase.Compare(x.Key, y.Key));
            return rel.Select(p => new DeviceChange(d, p.Key, p.Value, _reg));
        }
    }
}
