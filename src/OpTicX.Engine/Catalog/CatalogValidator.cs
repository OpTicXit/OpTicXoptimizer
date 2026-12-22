using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Catalog
{
    public static class CatalogValidator
    {
        public static readonly string[] KnownProfiles = { "seguro", "competitivo", "extremo", "torneo", "hardcore" };
        static readonly string[] RegistryKinds = { "dword", "qword", "string" };
        static readonly string[] Risks = { "low", "medium", "high" };
        static readonly string[] Types = { "toggle", "action", "info" };
        static readonly string[] Conditions = { "desktop-only", "laptop-warn", "tamper-off", "nvidia", "amd", "intel", "cpu-intel", "cpu-amd", "no-hdd-system", "no-printer", "no-bluetooth", "no-work", "no-remote", "undo-only" };
        // .NET, DirectPlay and old components for games, Media Features (codecs games use), virtualization, WSL and Hyper-V.
        static readonly string[] KeptFeatures = { "NetFx", "WCF-", "DirectPlay", "LegacyComponents", "MediaPlayback", "WindowsMediaPlayer", "VirtualMachinePlatform", "HypervisorPlatform", "Microsoft-Hyper-V", "Microsoft-Windows-Subsystem-Linux", "Containers" };
        static readonly string[] ServiceStates = { "disabled", "manual", "auto", "delayed-auto", "boot", "system" };
        static readonly string[] TaskStates = { "enabled", "disabled" };
        static readonly string[] SchemeAliases = { "balanced", "high-performance", "power-saver", "opticx", "ultimate" };
        static readonly string[] PowerModes = { "ac", "dc" };
        const string Absent = "<absent>";
        // Tokens concatenated into command lines (sc, bcdedit, powercfg).
        static readonly Regex Token = new Regex("^[A-Za-z0-9_.{}-]+$");
        static readonly Regex Guid = new Regex("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$");

        static bool Month(string s) => DateTime.TryParseExact(s, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        static bool Blank(string s) => string.IsNullOrWhiteSpace(s);
        static bool IsToken(string s) => s != null && Token.IsMatch(s);
        static bool IsLowerGuid(string s) => s != null && Guid.IsMatch(s) && s == s.ToLowerInvariant();

        // Only values the engine reads back identically (R1: invariant decimal) can ever be detected as applied.
        static bool CanonicalUInt(string v) =>
            v != null && uint.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var u) && u.ToString(CultureInfo.InvariantCulture) == v;
        static bool CanonicalULong(string v) =>
            v != null && ulong.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var u) && u.ToString(CultureInfo.InvariantCulture) == v;

        public static IReadOnlyList<string> Validate(Catalog catalog)
        {
            var errors = new List<string>();
            var seen = new HashSet<string>();
            // Change key -> id of the first tweak that uses it. Case-insensitive: the registry is.
            var keyOwner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // A withdrawn option may share a key with the one that replaces it: the backup slot keeps the true original for both.
            var retired = new HashSet<string>(catalog.Tweaks.Where(x => x.Conditions != null && x.Conditions.Contains("undo-only")).Select(x => x.Id));
            foreach (var t in catalog.Tweaks)
            {
                var id = t.Id;
                Action<string> err = m => errors.Add(id + ": " + m);

                if (!seen.Add(id)) err("duplicate id");
                if (Blank(t.Group)) err("missing group");
                if (!Risks.Contains(t.Risk)) err("unknown risk '" + t.Risk + "'");
                if (!Types.Contains(t.Type)) err("unknown type '" + t.Type + "'");
                if (t.Conditions != null && t.Conditions.Contains("undo-only") && t.Profiles != null && t.Profiles.Count > 0) err("an undo-only option cannot be in a profile");
                foreach (var c in (t.Conditions ?? new List<string>()).Where(c => !Conditions.Contains(c) && !Engine.Compatibility.RamMin.IsMatch(c))) err("unknown condition '" + c + "'");

                if (Blank(t.Name?.Es) || Blank(t.Name?.En) || Blank(t.Does?.Es) || Blank(t.Does?.En)) err("missing text");
                if (t.Risk != "low" && (Blank(t.Tradeoff?.Es) || Blank(t.Tradeoff?.En))) err("missing tradeoff");

                var profiles = t.Profiles ?? new List<string>();
                foreach (var p in profiles.Where(p => !KnownProfiles.Contains(p))) err("unknown profile '" + p + "'");
                var first = Array.FindIndex(KnownProfiles, profiles.Contains);
                if (first >= 0 && KnownProfiles.Skip(first).Any(p => !profiles.Contains(p))) err("profiles not cumulative");
                if (t.Experimental && profiles.Count > 0) err("experimental in a profile");
                if (t.Risk == "high" && (profiles.Contains("seguro") || profiles.Contains("competitivo"))) err("high risk outside extremo");

                var changes = t.Changes ?? new List<ChangeSpec>();
                if (t.Type == "toggle" && changes.Count == 0) err("toggle has no changes");
                if (t.Update != null && (t.Type != "info" || t.Update.Build <= 0 || t.Update.Revision <= 0 || !Month(t.Update.Month))) err("update is for info and needs month (yyyy-MM), build and revision");
                if (t.Cpu != null && (t.Type != "info" || t.Cpu.Hybrid == !Blank(t.Cpu.Fits))) err("cpu is for info and needs fits or hybrid");
                foreach (var p in new[] { t.Cpu?.Fits, t.Cpu?.Limited }) if (!Blank(p)) try { new Regex(p); } catch (ArgumentException) { err("bad cpu pattern '" + p + "'"); }
                if (t.Type == "info" && (changes.Count > 0 || (t.Profiles ?? new List<string>()).Count > 0)) err("info has changes or profiles");

                var tweakKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in changes)
                {
                    var specs = new object[] { c.Registry, c.Service, c.Task, c.Bcd, c.PowerScheme, c.PowerSetting, c.Device, c.PowerAttributes, c.Appx, c.DefenderExclusion, c.ReservedStorage, c.OptionalFeature, c.Feature, c.StartupItem, c.PnpDevice, c.TcpipInterface, c.TcpGlobal, c.Mmagent, c.NvidiaSetting, c.DiscordAcceleration, c.Dns }.Where(x => x != null).ToList();
                    if (specs.Count != 1) { err("change must have exactly one change type"); continue; }

                    string applied, def, key;
                    Func<string, bool> valueOk;
                    string valueError;
                    if (c.Registry != null)
                    {
                        var r = c.Registry;
                        applied = r.Applied; def = r.Default; key = "registry:" + r.Path + "\\" + r.Name + (r.Part == null ? "" : "#" + r.Part);
                        var path = r.Path ?? "";
                        if (!path.StartsWith(@"HKLM\") && !path.StartsWith(@"HKCU\")) err("bad registry hive");
                        if (!RegistryKinds.Contains(r.Kind)) err("bad registry kind");
                        if (Blank(r.Name)) err("missing registry name");
                        if (r.Part != null && (r.Kind != "string" || !IsToken(r.Part) || !IsToken(r.Applied))) err("registry part needs kind string and plain names");
                        valueOk = r.Kind == "dword" ? v => v == Absent || CanonicalUInt(v)
                            : r.Kind == "qword" ? v => v == Absent || CanonicalULong(v)
                            : (Func<string, bool>)(v => true);
                        valueError = "registry value is not <absent> or a canonical decimal";
                    }
                    else if (c.Service != null)
                    {
                        applied = c.Service.Applied; def = c.Service.Default; key = "service:" + c.Service.Name;
                        if (!IsToken(c.Service.Name)) err("bad token in service name '" + c.Service.Name + "'");
                        valueOk = v => ServiceStates.Contains(v);
                        valueError = "bad service start type";
                    }
                    else if (c.Task != null)
                    {
                        applied = c.Task.Applied; def = c.Task.Default; key = "task:" + c.Task.Path;
                        valueOk = v => TaskStates.Contains(v);
                        valueError = "bad task state";
                    }
                    else if (c.Bcd != null)
                    {
                        applied = c.Bcd.Applied; def = c.Bcd.Default; key = "bcd:" + c.Bcd.Element;
                        if (!IsToken(c.Bcd.Element)) err("bad token in bcd element '" + c.Bcd.Element + "'");
                        valueOk = v => v == Absent || (v != null && v == v.Trim() && v == v.ToLowerInvariant());
                        valueError = "bad bcd value (must be <absent> or lowercase without surrounding spaces)";
                    }
                    else if (c.PowerScheme != null)
                    {
                        applied = c.PowerScheme.Applied; def = c.PowerScheme.Default; key = applied == "ultimate" ? "power-scheme:ultimate" : "power-scheme";
                        valueOk = v => SchemeAliases.Contains(v) || (v != null && Guid.IsMatch(v));
                        valueError = "bad power scheme (alias or GUID)";
                    }
                    else if (c.Appx != null)
                    {
                        applied = c.Appx.Applied; def = c.Appx.Default; key = "appx:" + c.Appx.Package;
                        if (c.Appx.Package == null || !Changes.AppxChange.Name.IsMatch(c.Appx.Package)) err("bad appx package '" + c.Appx.Package + "'");
                        valueOk = v => v == "present" || v == "absent";
                        valueError = "appx value must be present or absent";
                    }
                    else if (c.DefenderExclusion != null)
                    {
                        applied = c.DefenderExclusion.Applied; def = c.DefenderExclusion.Default; key = "defender-exclusion:" + (c.DefenderExclusion.Path ?? "").ToLowerInvariant();
                        if (c.DefenderExclusion.Path == null || !Changes.DefenderExclusionChange.PathRule.IsMatch(c.DefenderExclusion.Path)) err("bad defender exclusion path '" + c.DefenderExclusion.Path + "'");
                        valueOk = v => v == "present" || v == "absent";
                        valueError = "defender-exclusion value must be present or absent";
                    }
                    else if (c.ReservedStorage != null)
                    {
                        applied = c.ReservedStorage.Applied; def = c.ReservedStorage.Default; key = "reserved-storage";
                        valueOk = v => v == "disabled" || v == "enabled";
                        valueError = "reserved-storage value must be disabled or enabled";
                    }
                    else if (c.StartupItem != null)
                    {
                        var n = c.StartupItem.Name ?? "";
                        applied = c.StartupItem.Applied; def = c.StartupItem.Default; key = "startup-item:" + n.ToLowerInvariant();
                        if (n.Trim().Length == 0 || n.IndexOfAny(new[] { '\\', '/' }) >= 0) err("bad startup item name '" + n + "'");
                        valueOk = v => v == "on" || v == "off";
                        valueError = "startup-item value must be on or off";
                    }
                    else if (c.OptionalFeature != null)
                    {
                        var n = c.OptionalFeature.Name ?? "";
                        applied = c.OptionalFeature.Applied; def = c.OptionalFeature.Default; key = "optional-feature:" + n;
                        if (!Changes.OptionalFeatureChange.Name.IsMatch(n)) err("bad optional feature name '" + n + "'");
                        // Games and tools depend on these: never offered.
                        if (KeptFeatures.Any(k => n.StartsWith(k, StringComparison.OrdinalIgnoreCase))) err("optional feature '" + n + "' is kept on purpose");
                        valueOk = v => v == "disabled" || v == "enabled";
                        valueError = "optional-feature value must be disabled or enabled";
                    }
                    else if (c.Feature != null)
                    {
                        applied = Changes.FeatureChange.On; def = Absent; key = "feature:" + c.Feature.Id;
                        if (c.Feature.Id == 0) err("feature needs an id");
                        if (c.Feature.Revision <= 0 || !Month(c.Feature.Update)) err("feature needs the update (yyyy-MM) and revision that bring it");
                        valueOk = v => v == Absent || v == Changes.FeatureChange.On;
                        valueError = "feature value must be on";
                    }
                    else if (c.PnpDevice != null)
                    {
                        var ids = c.PnpDevice.HardwareIds ?? new List<string>();
                        applied = "disabled"; def = "enabled"; key = "pnp-device:" + string.Join(",", ids);
                        if (ids.Count == 0 || ids.Any(h => Blank(h) || h.Any(char.IsWhiteSpace))) err("pnp-device needs non-empty hardware-ids without spaces");
                        valueOk = v => v == "disabled" || v == "enabled";
                        valueError = "pnp-device value must be disabled or enabled";
                    }
                    else if (c.TcpipInterface != null)
                    {
                        var r = c.TcpipInterface;
                        applied = r.Applied; def = r.Default; key = "tcpip-interface:" + r.Name;
                        if (Blank(r.Name)) err("missing tcpip-interface name");
                        if (r.Kind != "dword") err("bad tcpip-interface kind '" + r.Kind + "' (dword)");
                        valueOk = v => v == Absent || CanonicalUInt(v);
                        valueError = "tcpip-interface value is not <absent> or a canonical decimal";
                    }
                    else if (c.TcpGlobal != null)
                    {
                        var g = c.TcpGlobal;
                        applied = g.Applied; def = g.Default; key = "tcp-global:" + g.Name;
                        var known = g.Name != null && Changes.TcpGlobalChange.Allowed.TryGetValue(g.Name, out var values) ? values : new string[0];
                        valueOk = v => known.Contains(v);
                        valueError = "unknown tcp-global name or value";
                    }
                    else if (c.Mmagent != null)
                    {
                        applied = c.Mmagent.Applied; def = c.Mmagent.Default; key = "mmagent:" + c.Mmagent.Name;
                        if (c.Mmagent.Name != "PageCombining") err("unknown mmagent name '" + c.Mmagent.Name + "' (PageCombining)");
                        valueOk = v => v == "True" || v == "False";
                        valueError = "mmagent value is not True|False";
                    }
                    else if (c.NvidiaSetting != null)
                    {
                        applied = c.NvidiaSetting.Applied; def = Absent; key = "nvidia:" + c.NvidiaSetting.Name;
                        if (c.NvidiaSetting.Name == null || !Changes.NvidiaSettingChange.Ids.ContainsKey(c.NvidiaSetting.Name)) err("unknown nvidia-setting '" + c.NvidiaSetting.Name + "'");
                        if (t.Conditions == null || !t.Conditions.Contains("nvidia")) err("nvidia-setting needs the nvidia condition");
                        valueOk = v => v == Absent || v == Changes.NvidiaSettingChange.BelowHz || CanonicalUInt(v);
                        valueError = "nvidia-setting value is not a canonical decimal or display-hz-3";
                    }
                    else if (c.DiscordAcceleration != null)
                    {
                        applied = c.DiscordAcceleration.Applied; def = Absent; key = "discord";
                        valueOk = v => v == Absent || v == "off";
                        valueError = "discord-acceleration value is not off";
                    }
                    else if (c.Dns != null)
                    {
                        var ips = c.Dns.Servers ?? new List<string>();
                        applied = string.Join(",", ips); def = Absent; key = "dns";
                        if (ips.Count < 1 || ips.Count > 2 || ips.Any(i => !Changes.DnsChange.IsIpv4(i))) err("dns needs 1 or 2 IPv4 servers");
                        if (t.Category != "dns") err("dns changes belong in category dns (shown only as the Network page's one-at-a-time picker)");
                        valueOk = v => true;
                        valueError = "";
                    }
                    else if (c.PowerAttributes != null)
                    {
                        applied = c.PowerAttributes.Applied; key = "power-attributes";
                        def = "visible"; // no default in this spec; only "visible" is valid
                        valueOk = v => v == "visible";
                        valueError = "power-attributes applied must be 'visible'";
                    }
                    else if (c.Device != null)
                    {
                        var d = c.Device;
                        applied = d.Applied; def = d.Default; key = "device:" + d.Enumerator + ":" + d.ClassGuid + ":" + d.Target + ":" + d.Subkey + "\\" + d.Name;
                        if (!IsToken(d.Enumerator)) err("bad token in device enumerator '" + d.Enumerator + "'");
                        if (Blank(d.ClassGuid))
                        { if (d.Services == null || d.Services.Count == 0 || d.Services.Any(s => !IsToken(s))) err("bad token in device services (or set class-guid)"); }
                        else if (!IsToken(d.ClassGuid)) err("bad token in device class-guid");
                        if (d.Target != null && d.Target != "instance" && d.Target != "driver") err("bad device target '" + d.Target + "' (instance or driver)");
                        if (Blank(d.Subkey) && d.Target != "driver") err("missing device subkey");
                        if (Blank(d.Name)) err("missing device name");
                        if (d.Kind != "dword" && d.Kind != "binary" && d.Kind != "string") err("bad device kind '" + d.Kind + "' (dword, binary or string)");
                        valueOk = d.Kind != "binary" ? v => v == Absent || CanonicalUInt(v) : (Func<string, bool>)(v => v == Absent || v == Changes.ChangeFactory.OtherCore || (v != null && v.Length > 0 && v.Length % 2 == 0 && Regex.IsMatch(v, "^[0-9a-f]+$")));
                        valueError = "device value is not <absent>, a canonical decimal (dword or string) or lowercase even-length hex (binary)";
                    }
                    else
                    {
                        var s = c.PowerSetting;
                        applied = s.Applied; def = s.Default; key = "power-setting:" + (s.Scheme == "opticx" ? "opticx:" : "") + s.Subgroup + ":" + s.Setting + ":" + s.Mode;
                        if (s.Scheme != "opticx" || s.Mode != "ac") err("catalog power-setting must use scheme 'opticx' and mode 'ac'");
                        if (!PowerModes.Contains(s.Mode)) err("bad power mode '" + s.Mode + "' (ac or dc)");
                        // Canonical form only: backup keys are case-sensitive and the power screen keys by lowercase GUID.
                        if (!IsLowerGuid(s.Subgroup)) err("power subgroup must be a lowercase GUID, got '" + s.Subgroup + "'");
                        if (!IsLowerGuid(s.Setting)) err("power setting must be a lowercase GUID, got '" + s.Setting + "'");
                        valueOk = CanonicalUInt;
                        valueError = "power setting value is not a canonical decimal";
                    }

                    if (string.IsNullOrEmpty(applied) || string.IsNullOrEmpty(def)) err("change missing applied/default");
                    else if (!valueOk(applied) || !valueOk(def)) err(valueError + " (applied '" + applied + "', default '" + def + "')");
                    // power-attributes has no default of its own.
                    else if (applied == def && c.PowerAttributes == null) err("applied equals default for '" + key + "': the change does nothing");

                    if (tweakKeys.Add(key))
                    {
                        // The DNS providers share their target on purpose: the Network page keeps only one on, and the Catalog hides them.
                        if (c.Dns != null) { }
                        else if (keyOwner.TryGetValue(key, out var owner) && owner != id)
                        {
                            if (retired.Contains(owner)) keyOwner[key] = id;
                            else if (!retired.Contains(id)) err("change key '" + key + "' is also used by tweak '" + owner + "'");
                        }
                        else keyOwner[key] = id;
                    }
                }
            }

            return errors;
        }
    }
}
