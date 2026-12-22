using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Build;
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
        public void InstallNotesText_RealFile_HasEsAndEnForEveryKey_AllProfilesAndCategories()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var text = OpTicX.Engine.Install.InstallNotesText.Load(Path.Combine(dir.FullName, "catalog-notes", "install-notes.yml"));
            // Reflection over every LocalizedText property proves each kebab-case key (file-name, ...) bound.
            var all = typeof(OpTicX.Engine.Install.InstallNotesText).GetProperties()
                .Where(p => p.PropertyType == typeof(LocalizedText)).Select(p => (p.Name, (LocalizedText)p.GetValue(text))).ToList();
            Assert.Equal(32, all.Count);
            foreach (var (name, t) in all) Assert.True(t != null && !string.IsNullOrWhiteSpace(t.Es) && !string.IsNullOrWhiteSpace(t.En), name);
            Assert.Equal("Notas de OpTicX.txt", text.FileName.Es);
            Assert.Equal("OpTicX notes.txt", text.FileName.En);
            foreach (var id in new[] { "seguro", "competitivo", "extremo", "torneo", "hardcore" }) Assert.Contains(id, text.Profiles.Keys);
            foreach (var t in text.Profiles.Values.Concat(text.Categories.Values)) Assert.False(string.IsNullOrWhiteSpace(t.Es) || string.IsNullOrWhiteSpace(t.En));
            foreach (var c in Load().Tweaks.Select(t => t.Category).Distinct()) Assert.Contains(c, text.Categories.Keys);
        }

        // Windows would refuse to start, sign in or get online without these: no option may name one.
        [Fact]
        public void RealCatalog_NoOptionTouchesAVitalService()
        {
            foreach (var t in Load().Tweaks)
                foreach (var c in t.Changes ?? new List<ChangeSpec>())
                {
                    if (c.Service?.Applied == "disabled") Assert.False(OpTicX.Engine.Tools.ServiceRules.IsVital(c.Service.Name), t.Id + ": " + c.Service.Name);
                    if (c.Registry?.Name == "Start") Assert.False(OpTicX.Engine.Tools.ServiceRules.IsVital(Path.GetFileName(c.Registry.Path)), t.Id + ": " + c.Registry.Path);
                }
        }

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

        // Profile sheets docs/perfiles/1-seguro.md to 4-torneo.md: id -> (group, first profile, risk).
        static readonly Dictionary<string, (string Group, string First, string Risk)> Sheet = new Dictionary<string, (string, string, string)>
        {
            ["gamedvr-off"] = ("gaming-capture", "seguro", "low"),
            ["fso-off"] = ("fso", "seguro", "low"),
            ["mpo-off"] = ("mpo", "seguro", "low"),
            ["network-throttling-off"] = ("network", "seguro", "low"),
            ["system-responsiveness"] = ("system-responsiveness", "seguro", "low"),
            ["hags-on"] = ("hags", "seguro", "low"),
            ["opticx-power-plan"] = ("power-plan", "seguro", "low"),
            ["background-apps-off"] = ("background-apps", "seguro", "low"),
            ["telemetry-basic"] = ("telemetry-basic", "seguro", "low"),
            ["ads-suggestions-off"] = ("ads", "seguro", "low"),
            ["print-spooler-off"] = ("services-print", "competitivo", "low"),
            ["services-unused-off"] = ("services-unused", "competitivo", "low"),
            ["diagtrack-off"] = ("telemetry-full", "competitivo", "low"),
            ["cpu-parking-off"] = ("cpu-power", "competitivo", "medium"),
            ["usb-pcie-power-off"] = ("usb-pcie-power", "competitivo", "low"),
            ["nic-power-off"] = ("network-power", "competitivo", "low"),
            ["cpu-boost-epp"] = ("cpu-boost", "competitivo", "low"),
            ["power-hidden-visible"] = ("power-hidden", "competitivo", "low"),
            ["hibernation-off"] = ("hibernation", "competitivo", "low"),
            ["mouse-accel-off"] = ("mouse-accel", "competitivo", "low"),
            ["ntfs-last-access-off"] = ("ntfs-last-access", "competitivo", "low"),
            ["copilot-cortana-off"] = ("copilot-cortana", "competitivo", "low"),
            ["appx-clipchamp"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-news"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-weather"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-solitaire"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-tips"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-feedback"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-maps"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-todo"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-teams"] = ("apps-preinstalled", "competitivo", "low"),
            ["appx-family"] = ("apps-preinstalled", "competitivo", "low"),
            ["nvidia-min-quality"] = ("nvidia-min-quality", "competitivo", "low"),
            ["nvidia-ansel-off"] = ("nvidia-min-quality", "competitivo", "low"),
            // docs/perfiles/3-extremo.md and 4-torneo.md (incl. 8000 Hz peripherals).
            ["cpu-mitigations-off"] = ("cpu-mitigations", "extremo", "high"),
            ["vbs-hvci-off"] = ("vbs-hvci", "extremo", "high"),
            ["defender-game-exclusions"] = ("defender-exclusions", "extremo", "medium"),
            ["wsearch-off"] = ("search-index", "extremo", "medium"),
            ["sysmain-off"] = ("sysmain", "extremo", "medium"),
            ["smartscreen-off"] = ("smartscreen", "torneo", "high"),
            ["uac-no-prompt"] = ("uac-silent", "torneo", "high"),
            ["wu-manual"] = ("wu-manual", "torneo", "high"),
            ["hypervisor-off"] = ("hypervisor", "torneo", "medium"),
            ["usb-device-power-off"] = ("usb-device-power", "torneo", "low"),
            ["cpu-idle-off"] = ("cpu-idle", "torneo", "medium"),
            ["xhci-msi-affinity"] = ("usb-interrupts", "torneo", "high"),
            // docs/perfiles/5-hardcore.md.
            ["settings-hide-security"] = ("settings-pages", "hardcore", "high"),
        };

        static PlaybookText LoadText()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return PlaybookText.Load(Path.Combine(dir.FullName, "catalog-notes", "playbook.yml"));
        }

        static readonly string[] WarningPages = { "extremo", "torneo", "hardcore" };

        [Fact]
        public void RealCatalog_ExtremeTorneoGroups()
        {
            // Task 5 table: group -> playbook page.
            var pages = new Dictionary<string, string>
            {
                ["cpu-mitigations"] = "extremo", ["vbs-hvci"] = "extremo", ["defender-exclusions"] = "extremo",
                ["search-index"] = "review", ["sysmain"] = "review",
                ["smartscreen"] = "torneo", ["uac-silent"] = "torneo", ["wu-manual"] = "torneo",
                ["hypervisor"] = "torneo", ["usb-device-power"] = "review", ["cpu-idle"] = "torneo", ["usb-interrupts"] = "torneo",
            };
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            var text = LoadText();
            foreach (var kv in Sheet.Where(s => s.Value.First == "extremo" || s.Value.First == "torneo"))
            {
                Assert.True(byId.TryGetValue(kv.Key, out var t), "missing " + kv.Key);
                Assert.Equal(kv.Value.Group, t.Group);
                Assert.Equal(kv.Value.First, CatalogValidator.KnownProfiles.First(t.Profiles.Contains));
                Assert.True(text.Groups.TryGetValue(t.Group, out var g), "no playbook group " + t.Group);
                Assert.True(pages[t.Group] == g.Page, t.Group + ": page " + g.Page + ", table says " + pages[t.Group]);
            }
            Assert.Equal(pages.Count, Sheet.Count(s => s.Value.First == "extremo" || s.Value.First == "torneo"));
        }

        [Fact]
        public void RealCatalog_HardcoreGroups()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            var text = LoadText();
            // id -> opt-in ("Marcados por defecto (decidido)" in 5-hardcore.md).
            var optIn = new Dictionary<string, bool>
            {
                ["settings-hide-security"] = true, // uac-off and wu-off left Hardcore 2026-12-20: they break the Store and Game Pass
            };
            foreach (var kv in optIn)
            {
                Assert.True(byId.TryGetValue(kv.Key, out var t), "missing " + kv.Key);
                Assert.Equal(new List<string> { "hardcore" }, t.Profiles);
                Assert.Equal(kv.Value, t.OptIn);
                Assert.True(text.Groups.TryGetValue(t.Group, out var g), "no playbook group " + t.Group);
                Assert.Equal("hardcore", g.Page);
                if (kv.Value) Assert.Contains("Rendimiento: ninguno", g.Text.Es);
            }
            Assert.Equal(optIn.Count, Sheet.Count(s => s.Value.First == "hardcore"));
            // Plan decision 3: WaaSMedicSvc is protected and never touched; the tradeoff says Windows may revert it.
            var wu = byId["wu-off"];
            Assert.DoesNotContain(wu.Changes, c => c.Service?.Name.IndexOf("WaaSMedic", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Contains("Revertido por Windows", wu.Tradeoff.Es);
        }

        [Fact]
        public void RealCatalog_HasEveryPieceTheCopilotButtonUses()
        {
            var ids = Load().Tweaks.Select(t => t.Id).ToList();
            Assert.All(OpTicX.App.ViewModels.CatalogSliceViewModel.Copilot, id => Assert.Contains(id, ids));
        }

        [Fact]
        public void RealCatalog_AppOnlyHasNoProfiles()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            var text = LoadText();
            foreach (var (id, group) in new[] { ("wifi-off", "wifi"), ("bluetooth-off", "bluetooth"), ("svchost-split", "svchost-split"), ("devices-unused-off", "devices-unused"), ("devices-timers-off", "devices-timers") })
            {
                Assert.True(byId.TryGetValue(id, out var t), "missing " + id);
                Assert.Empty(t.Profiles);
                Assert.Equal(group, t.Group);
                Assert.False(text.Groups.ContainsKey(group), group + " must not be in playbook.yml");
            }
        }

        // Settings Microsoft documents as unused, ignored or risky to data stay out of every profile (registry inventory, 0.9.8).
        [Fact]
        public void RealCatalog_RetiredRegistrySettings_StayOutOfProfiles()
        {
            var tweaks = Load().Tweaks;
            foreach (var id in new[] { "mmcss-games", "win32-priority", "nagle-off", "global-timer-resolution", "large-system-cache" })
                Assert.Contains("undo-only", tweaks.Single(t => t.Id == id).Conditions);
            var fast = tweaks.Single(t => t.Id == "fast-shutdown");
            Assert.Equal("high", fast.Risk); Assert.Empty(fast.Profiles);
            var inProfiles = tweaks.Where(t => t.Profiles != null && t.Profiles.Count > 0).SelectMany(t => t.Changes ?? new List<Catalog.ChangeSpec>()).ToList();
            Assert.DoesNotContain(inProfiles, c => c.Registry != null && new[] { "SFIO Priority", "GPU Priority", "GlobalTimerResolutionRequests", "AutoEndTasks", "IoPageLockLimit", "SecondLevelDataCache" }.Contains(c.Registry.Name));
            foreach (var id in new[] { "mmcss-myths-info", "scheduler-quantum-info", "timer-resolution-info", "memory-legacy-info", "network-myths-info", "input-myths-info", "shutdown-timeouts-info" })
                Assert.Equal("info", tweaks.Single(t => t.Id == id).Type);
            foreach (var id in new[] { "mmcss-games-category", "tcp-ack-immediate", "ndu-off", "keyboard-delay-short" })
                Assert.Empty(tweaks.Single(t => t.Id == id).Profiles);
        }

        [Fact]
        public void RealCatalog_DefenderNeedsTamperOff()
        {
            var t = Load().Tweaks.Single(x => x.Id == "defender-realtime-off");
            Assert.Contains("tamper-off", t.Conditions ?? new List<string>());
        }

        // Two ways to stop Windows Update; only one of them may cut the Store off.
        [Fact]
        public void RealCatalog_WindowsUpdate_KeepStore_TouchesNothingTheStoreNeeds()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            var off = byId["wu-off"]; var keep = byId["wu-off-keep-store"];
            Assert.Empty(off.Profiles); Assert.Empty(keep.Profiles);
            Assert.All(keep.Changes, c => Assert.NotNull(c.Registry));
            Assert.DoesNotContain(keep.Changes, c => c.Registry.Name == "DoNotConnectToWindowsUpdateInternetLocations");
            Assert.Contains(keep.Changes, c => c.Registry?.Name == "UseWUServer" && c.Registry.Applied == "1");
            // Neither shares a value with the option Tournament applies: undoing one would undo the other.
            var manual = byId["wu-manual"].Changes.Select(c => c.Registry.Path + c.Registry.Name).ToList();
            Assert.DoesNotContain(off.Changes.Concat(keep.Changes).Where(c => c.Registry != null), c => manual.Contains(c.Registry.Path + c.Registry.Name));
        }

        [Fact]
        public void RealCatalog_EdgeUpdate_LeavesTheServiceThatGuardsPasswords()
        {
            var edge = Load().Tweaks.Where(t => t.Id.StartsWith("edge-")).ToList();
            Assert.DoesNotContain(edge.SelectMany(t => t.Changes), c => c.Service?.Name == "MicrosoftEdgeElevationService");
            Assert.All(edge.Where(t => t.Id.StartsWith("edge-update")), t => { Assert.Empty(t.Profiles); Assert.Contains("WebView2", t.Tradeoff.Es); }); // no security fixes: said, and never on its own
        }

        [Fact]
        public void RealCatalog_OptInDesktopOnly()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            Assert.True(byId["cpu-idle-off"].OptIn);
            Assert.Contains("desktop-only", byId["cpu-idle-off"].Conditions ?? new List<string>());
            Assert.True(byId["xhci-msi-affinity"].OptIn);
            // MSI comes from the controller's INF; deleting MSISupported on revert would hurt, so it is never touched.
            Assert.DoesNotContain(byId["xhci-msi-affinity"].Changes, c => c.Device?.Name == "MSISupported");
            Assert.False(byId.ContainsKey("cdfs-udfs-off"), "cdfs/udfs are disabled by default: the function changed nothing");
            Assert.Contains("laptop-warn", byId["usb-device-power-off"].Conditions ?? new List<string>());
        }

        [Fact]
        public void RealCatalog_UsbDevicePowerCoversHidAndHubs()
        {
            var devices = Load().Tweaks.Single(t => t.Id == "usb-device-power-off").Changes.Select(c => c.Device).ToList();
            // HidUsb stores SelectiveSuspendEnabled as REG_BINARY; a dword change would skip those instances.
            var ss = Assert.Single(devices, d => d.Name == "SelectiveSuspendEnabled");
            Assert.Equal("binary", ss.Kind);
            Assert.Equal("00", ss.Applied);
            // USBHUB3 is KMDF: the "allow the computer to turn off this device" box lives in Device Parameters\WDF.
            var wdf = Assert.Single(devices, d => d.Name == "IdleInWorkingState");
            Assert.Equal(@"Device Parameters\WDF", wdf.Subkey);
            Assert.Equal(new[] { "USBHUB3" }, wdf.Services);
            Assert.Equal("0", wdf.Applied);
            Assert.Equal("1", wdf.Default); // observed on both hubs; <absent> would make RestoreDefaults delete it
        }

        [Fact]
        public void RealCatalog_SmartScreenLeavesEdgeAlone()
        {
            var t = Load().Tweaks.Single(x => x.Id == "smartscreen-off");
            Assert.DoesNotContain(t.Changes, c => c.Registry != null && c.Registry.Path.IndexOf(@"\Edge", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void RealCatalog_HighRiskOnWarningPages()
        {
            var text = LoadText();
            foreach (var t in Load().Tweaks.Where(t => t.Risk == "high" && t.Profiles.Count > 0)) // app-only tweaks never reach a page
            {
                Assert.True(text.Groups.TryGetValue(t.Group, out var g), "no playbook group " + t.Group);
                Assert.True(WarningPages.Contains(g.Page), t.Id + ": high risk on page " + g.Page);
            }
            Assert.Contains(Load().Tweaks, t => t.Risk == "high");
        }

        [Fact]
        public void RealCatalog_ProfilesMatchSheets()
        {
            var byId = Load().Tweaks.ToDictionary(t => t.Id);
            foreach (var kv in Sheet)
            {
                Assert.True(byId.TryGetValue(kv.Key, out var t), "missing " + kv.Key);
                Assert.Equal(kv.Value.Group, t.Group);
                Assert.Equal(kv.Value.First, CatalogValidator.KnownProfiles.First(t.Profiles.Contains));
                Assert.True(kv.Value.Risk == t.Risk, kv.Key + ": risk " + t.Risk + ", sheet says " + kv.Value.Risk);
            }
        }

        [Fact]
        public void RealCatalog_NeverList()
        {
            // docs/perfiles/README.md, "Lo que ningún perfil hace". The author allowed these two by hand only (2026-12-13).
            var never = new[] { "EnableActiveProbing", "DisabledComponents", "MouseDataQueueSize", "csrss" };
            var byHand = new[] { "useplatformtick", "LargeSystemCache" };
            // Apps the Competitive sheet keeps.
            var keptApps = new[] { "Store", "Xbox", "Gaming", "Photos", "Calculator", "Notepad", "Paint", "Terminal", "ScreenSketch", "Snipping" };
            foreach (var t in Load().Tweaks)
                foreach (var c in t.Changes ?? new List<ChangeSpec>())
                {
                    foreach (var s in Strings(c))
                        Assert.False(never.Any(n => s.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0), t.Id + " touches '" + s + "'");
                    if (Strings(c).Any(s => byHand.Contains(s))) Assert.True(t.Experimental && t.Profiles.Count == 0, t.Id);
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

        // Author's rule (2026-12-12): everything says what you gain and lose, and nothing added since 0.6.4 enters a profile.
        [Fact]
        public void RealCatalog_EveryEntryHasBenefit_AndNewOnesStayOutOfProfiles()
        {
            var cat = Load();
            Assert.All(cat.Tweaks, t => Assert.False(string.IsNullOrWhiteSpace(t.Benefit?.Es) || string.IsNullOrWhiteSpace(t.Benefit?.En), t.Id + " has no benefit"));
            foreach (var id in new[] { "nvidia-p0-force", "nvidia-hdcp-off", "dma-protection-off", "security-notifications-off", "defender-scheduled-scans-off", "game-mode-off" })
                Assert.Empty(cat.Tweaks.Single(t => t.Id == id).Profiles);
            Assert.Equal(95, cat.Tweaks.Count(t => t.Profiles.Count > 0)); // 2026-12-22: the author added nvidia-min-quality and nvidia-ansel-off, unticked. Before: 101 approved 2026-12-18; 2026-12-20 the author kept Defender on and the Store working: defender-realtime-off, uac-off, wu-off left; then the registry inventory withdrew mmcss-games, win32-priority, nagle-off, global-timer-resolution and took fast-shutdown out. A new entry in a profile needs the author's approval
        }

        // One unticked box from Competitive up. Ansel is a tweak of its own: a card that refuses it must not leave the rest half applied.
        [Fact]
        public void RealCatalog_NvidiaMinQuality_IsOneUntickedPlaybookBox()
        {
            var cat = Load();
            var group = cat.Tweaks.Where(t => t.Group == "nvidia-min-quality").ToList();
            Assert.Equal(new[] { "nvidia-ansel-off", "nvidia-min-quality" }, group.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal));
            Assert.All(group, t => { Assert.True(t.OptIn); Assert.Contains("nvidia", t.Conditions); });
            Assert.Equal("ANSEL_ALLOW", Assert.Single(group.Single(t => t.Id == "nvidia-ansel-off").Changes).NvidiaSetting.Name);
            foreach (var lang in new[] { "es", "en" })
            {
                var pb = PlaybookGenerator.Generate(cat, LoadText(), lang, "1.0.0");
                var boxes = System.Xml.Linq.XDocument.Parse(pb.Conf).Descendants("CheckboxOption").Where(o => o.Element("Name").Value.EndsWith("-nvidia-min-quality")).ToList();
                Assert.Equal(new[] { "comp", "ext", "tor", "hc" }.Select(p => p + "-nvidia-min-quality"), boxes.Select(o => o.Element("Name").Value));
                Assert.All(boxes, o => Assert.Equal("false", o.Attribute("IsChecked").Value));
                Assert.Contains("--apply-group nvidia-min-quality --profile competitivo", pb.MainYml);
                Assert.DoesNotContain("--apply-group nvidia-min-quality --profile seguro", pb.MainYml);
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
