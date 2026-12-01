using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class RealCatalogTests
    {
        static Catalog.Catalog Load()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog"));
        }

        // Every text a change carries: registry paths and names, service names, bcd elements, appx packages...
        static IEnumerable<string> Strings(ChangeSpec c) => new[]
        {
            c.Registry?.Path, c.Registry?.Name, c.Service?.Name, c.Task?.Path, c.Bcd?.Element,
            c.Device?.Subkey, c.Device?.Name, c.Appx?.Package, c.DefenderExclusion?.Path,
        }.Where(s => s != null);

        [Fact]
        public void RealCatalog_LoadsAndIsValid()
        {
            var cat = Load();
            Assert.Empty(CatalogValidator.Validate(cat));
            var ids = cat.Tweaks.Select(t => t.Id).ToList();
            Assert.Contains("gamedvr-off", ids);
            Assert.Contains("network-throttling-off", ids);
            Assert.Contains("print-spooler-off", ids);
        }

        // Profile sheets docs/perfiles/1-seguro.md and 2-competitivo.md: id -> (group, first profile).
        static readonly Dictionary<string, (string Group, string First)> Sheet = new Dictionary<string, (string, string)>
        {
            ["gamedvr-off"] = ("gaming-capture", "seguro"),
            ["fso-off"] = ("fso", "seguro"),
            ["mpo-off"] = ("mpo", "seguro"),
            ["mmcss-games"] = ("mmcss-games", "seguro"),
            ["network-throttling-off"] = ("network", "seguro"),
            ["system-responsiveness"] = ("system-responsiveness", "seguro"),
            ["hags-on"] = ("hags", "seguro"),
            ["opticx-power-plan"] = ("power-plan", "seguro"),
            ["background-apps-off"] = ("background-apps", "seguro"),
            ["telemetry-basic"] = ("telemetry-basic", "seguro"),
            ["ads-suggestions-off"] = ("ads", "seguro"),
            ["print-spooler-off"] = ("services-print", "competitivo"),
            ["services-unused-off"] = ("services-unused", "competitivo"),
            ["diagtrack-off"] = ("telemetry-full", "competitivo"),
            ["cpu-parking-off"] = ("cpu-power", "competitivo"),
            ["usb-pcie-power-off"] = ("usb-pcie-power", "competitivo"),
            ["nic-power-off"] = ("network-power", "competitivo"),
            ["cpu-boost-epp"] = ("cpu-boost", "competitivo"),
            ["win32-priority"] = ("foreground-priority", "competitivo"),
            ["global-timer-resolution"] = ("timer-resolution", "competitivo"),
            ["power-hidden-visible"] = ("power-hidden", "competitivo"),
            ["hibernation-off"] = ("hibernation", "competitivo"),
            ["mouse-accel-off"] = ("mouse-accel", "competitivo"),
            ["ntfs-last-access-off"] = ("ntfs-last-access", "competitivo"),
            ["copilot-cortana-off"] = ("copilot-cortana", "competitivo"),
            ["appx-clipchamp"] = ("apps-preinstalled", "competitivo"),
            ["appx-news"] = ("apps-preinstalled", "competitivo"),
            ["appx-weather"] = ("apps-preinstalled", "competitivo"),
            ["appx-solitaire"] = ("apps-preinstalled", "competitivo"),
            ["appx-tips"] = ("apps-preinstalled", "competitivo"),
            ["appx-feedback"] = ("apps-preinstalled", "competitivo"),
            ["appx-maps"] = ("apps-preinstalled", "competitivo"),
            ["appx-todo"] = ("apps-preinstalled", "competitivo"),
            ["appx-teams"] = ("apps-preinstalled", "competitivo"),
            ["appx-family"] = ("apps-preinstalled", "competitivo"),
        };

        [Fact]
        public void RealCatalog_ProfilesMatchSheets()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            foreach (var kv in Sheet)
            {
                Assert.True(byId.TryGetValue(kv.Key, out var t), "missing " + kv.Key);
                Assert.Equal(kv.Value.Group, t.Group);
                Assert.Equal(kv.Value.First, CatalogValidator.KnownProfiles.First(t.Profiles.Contains));
            }
        }

        [Fact]
        public void RealCatalog_NeverList()
        {
            // docs/perfiles/README.md, "Lo que ningún perfil hace".
            var never = new[] { "useplatformtick", "EnableActiveProbing", "DisabledComponents", "LargeSystemCache", "MouseDataQueueSize", "csrss" };
            // Apps the Competitive sheet keeps.
            var keptApps = new[] { "Store", "Xbox", "Gaming", "Photos", "Calculator", "Notepad", "Paint", "Terminal", "ScreenSketch", "Snipping" };
            foreach (var t in Load().Tweaks)
                foreach (var c in t.Changes ?? new List<ChangeSpec>())
                {
                    foreach (var s in Strings(c))
                        Assert.False(never.Any(n => s.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0), t.Id + " touches '" + s + "'");
                    if (c.Appx != null)
                        Assert.False(keptApps.Any(a => c.Appx.Package.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0), t.Id + " removes " + c.Appx.Package);
                }
        }

        [Fact]
        public void RealCatalog_LaptopRules()
        {
            var cat = Load();
            foreach (var c in cat.Tweaks.SelectMany(t => t.Changes ?? new List<ChangeSpec>()).Where(c => c.PowerSetting != null))
                Assert.Equal("ac", c.PowerSetting.Mode);
            var byId = cat.Tweaks.ToDictionary(t => t.Id);
            foreach (var id in new[] { "mpo-off", "opticx-power-plan", "cpu-parking-off", "usb-pcie-power-off", "nic-power-off", "cpu-boost-epp", "hibernation-off" })
            {
                Assert.True(byId.TryGetValue(id, out var t), "missing " + id);
                Assert.Contains("laptop-warn", t.Conditions ?? new List<string>());
            }
        }

        [Fact]
        public void RealCatalog_EverySourceIsUrl()
        {
            foreach (var t in Load().Tweaks)
            {
                Assert.True(t.Sources != null && t.Sources.Count > 0, t.Id + " has no sources");
                foreach (var s in t.Sources)
                    Assert.True(Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps, t.Id + ": '" + s + "' is not an https URL");
            }
        }
    }
}
