using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using OpTicX.App;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class NvidiaProfilesTests : IDisposable
    {
        class Picky : FakeNvidia, INvidiaDriver { void INvidiaDriver.Set(uint id, uint? v) { if (id == 0x10AFB768) throw new InvalidOperationException("write failed (-160)"); Set(id, v); } }

        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-nip-" + Guid.NewGuid().ToString("N"));
        public NvidiaProfilesTests() { Directory.CreateDirectory(dir); System.Threading.SynchronizationContext.SetSynchronizationContext(null); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch { } }
        string File_ => Path.Combine(dir, "p.txt");
        static NvidiaCard Card(string id) => NvidiaProfiles.Cards.Single(c => c.Id == id);
        static uint Value(string id, string mode, string name) => NvidiaProfiles.Settings(Card(id), mode).Single(s => s.Key == name).Value;

        [Theory]
        [InlineData("NVIDIA GeForce RTX 3050 Laptop GPU", false, "RTX 3050|laptop"), InlineData("NVIDIA GeForce RTX 3050 6GB Laptop GPU", true, "RTX 3050|laptop"), InlineData("NVIDIA GeForce RTX 3050", false, "RTX 3050")]
        [InlineData("NVIDIA GeForce RTX 4070 Ti SUPER", false, "RTX 4070 Ti SUPER"), InlineData("NVIDIA GeForce GTX 1060 3GB", false, "GTX 1060"), InlineData("NVIDIA GeForce GTX 1060", true, "GTX 1060|laptop")]
        [InlineData("NVIDIA GeForce RTX 2070 with Max-Q Design", false, "RTX 2070|laptop"), InlineData("NVIDIA GeForce MX450", true, "MX450|laptop"), InlineData("NVIDIA GeForce GTX 960M", true, "GTX 960M|laptop")]
        [InlineData("NVIDIA TITAN X (Pascal)", false, "TITAN X (Pascal)"), InlineData("NVIDIA RTX 4000 Ada Generation", false, null), InlineData("NVIDIA Quadro P2000", false, null), InlineData(null, false, null)]
        public void Finds_the_card_windows_names(string name, bool laptop, string id) => Assert.Equal(id, NvidiaProfiles.Find(name, laptop)?.Id);

        [Fact] public void Every_card_has_three_files_profile_inspector_can_read()
        {
            Assert.Equal(NvidiaProfiles.Cards.Count, NvidiaProfiles.Cards.Select(c => c.Id).Distinct().Count());
            foreach (var s in NvidiaProfiles.Series) Assert.Contains(NvidiaProfiles.Cards, c => c.Series == s);
            foreach (var c in NvidiaProfiles.Cards)
            {
                var three = NvidiaProfiles.Modes.Select(m => NvidiaProfiles.Settings(c, m)).ToList();
                Assert.Equal(3, three.Select(p => string.Join(",", p)).Distinct().Count());
                Assert.All(three, p => { Assert.Equal(p.Count, p.Select(x => x.Key).Distinct().Count()); Assert.All(p, x => Assert.True(NvidiaSettingChange.Ids.ContainsKey(x.Key), x.Key)); Assert.Equal(three[0].Select(x => x.Key), p.Select(x => x.Key)); });
                foreach (var m in NvidiaProfiles.Modes)
                {
                    var file = XDocument.Load(new MemoryStream(NvidiaProfiles.Nip(c, m)));
                    Assert.Equal("Base Profile", file.Descendants("ProfileName").Single().Value);
                    Assert.Equal(NvidiaProfiles.Settings(c, m).Select(s => NvidiaSettingChange.Ids[s.Key] + "=" + s.Value), file.Descendants("ProfileSetting").Select(s => s.Element("SettingID").Value + "=" + s.Element("SettingValue").Value));
                }
            }
        }

        [Fact] public void Settings_follow_the_series_the_tier_and_the_mode()
        {
            Assert.Equal(13u, Value("RTX 4070", "performance", "NGX_DLSS_SR_OVERRIDE_RENDER_PRESET_SELECTION"));
            Assert.Equal(11u, Value("RTX 3070", "performance", "NGX_DLSS_SR_OVERRIDE_RENDER_PRESET_SELECTION")); // no FP8: the lighter model
            Assert.Equal(3u, Value("RTX 5070", "performance", "NGX_DLSSG_MULTI_FRAME_COUNT"));
            Assert.DoesNotContain(NvidiaProfiles.Settings(Card("RTX 4090"), "performance"), s => s.Key == "NGX_DLSSG_MULTI_FRAME_COUNT");
            Assert.DoesNotContain(NvidiaProfiles.Settings(Card("GTX 1660"), "performance"), s => s.Key.StartsWith("NGX_"));
            Assert.Equal(GpuTier.Entry, Card("RTX 3050|laptop").Tier); Assert.Equal(GpuTier.High, Card("RTX 3080").Tier); Assert.Equal(GpuTier.Mid, Card("RTX 3070|laptop").Tier);
            Assert.Equal(8u, Value("GTX 1650", "quality", "ANISO_MODE_LEVEL")); Assert.Equal(16u, Value("RTX 4080", "quality", "ANISO_MODE_LEVEL"));
            Assert.Equal(1u, Value("RTX 4080", "latency", "PRERENDERLIMIT")); Assert.Equal(0u, Value("RTX 4080", "performance", "PRERENDERLIMIT"));
        }

        [Fact] public void Applies_switches_and_goes_back_to_what_was_there()
        {
            var nv = new FakeNvidia(); nv.Set_[0x1057EB71] = 3; nv.Set_[0x10835002] = 141;
            var before = new Dictionary<uint, uint>(nv.Set_);
            var store = new NvidiaProfileStore(nv, File_);
            Assert.Empty(store.Apply(Card("RTX 5070"), "performance")); Assert.Equal(1u, nv.Set_[0x1057EB71]); Assert.Equal(3u, nv.Set_[0x104D6667]);
            store.Apply(Card("GTX 1060"), "quality"); // the second profile knows no DLSS: nothing of the first stays
            Assert.Equal(5u, nv.Set_[0x1057EB71]); Assert.DoesNotContain(0x104D6667u, nv.Set_.Keys);
            var again = new NvidiaProfileStore(nv, File_); again.Read();
            Assert.Equal("GTX 1060", again.CardId); Assert.Equal("quality", again.Mode); Assert.Equal(0, again.Changed);
            again.Undo(); again.Forget(); Assert.Equal(before.OrderBy(x => x.Key), nv.Set_.OrderBy(x => x.Key)); Assert.False(File.Exists(File_));

            // What the user changes afterwards is theirs.
            store.Apply(Card("RTX 3050|laptop"), "latency"); nv.Set_[0x10835002] = 60; store.Read(); Assert.Equal(1, store.Changed);
            store.Undo(); Assert.Equal(60u, nv.Set_[0x10835002]); Assert.Equal(3u, nv.Set_[0x1057EB71]);
        }

        [Fact] public void A_setting_the_driver_refuses_is_skipped_and_no_driver_changes_nothing()
        {
            var nv = new Picky(); var store = new NvidiaProfileStore(nv, File_);
            Assert.Equal("NGX_DLSS_SR_MODE", Assert.Single(store.Apply(Card("RTX 3060"), "performance")));
            store.Read(); Assert.Equal(0, store.Changed); store.Undo(); Assert.Empty(nv.Set_);
            store.Forget(); nv.Available = false; Assert.Throws<InvalidOperationException>(() => store.Apply(Card("RTX 3060"), "latency")); Assert.False(File.Exists(File_));
        }

        [Fact] public async Task Page_picks_this_card_asks_saves_the_file_and_applies()
        {
            var nv = new FakeNvidia(); var asked = new List<string>(); var answer = false;
            var ctx = new CliContext { NvidiaProfile = new NvidiaProfileStore(nv, File_), Gpus = () => new[] { new GpuCard { Name = "NVIDIA GeForce RTX 3050 Laptop GPU", Vendor = "nvidia" } }, System = new SystemInfo(26100, true, new List<string> { "nvidia" }) };
            var loc = new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES"));
            var vm = new NvidiaProfilesViewModel(ctx, loc, new OperationRunner(null), t => { asked.Add(t); return answer; }, null, Path.Combine(dir, "nip"));
            vm.OnShown(); await vm.Current;
            ToolRow Row(string id) => vm.Rows.Single(r => r.Id == id);
            Assert.Equal("RTX 3050|laptop", Row("card").Option.Id); Assert.Equal("30", Row("series").Option.Id);
            Row("series").Option = Row("series").Options.Single(o => o.Id == "50"); Assert.Equal("RTX 5050", Row("card").Option.Id); Assert.NotEqual("", Row("card").Warning);
            Row("series").Option = Row("series").Options.Single(o => o.Id == "30"); Assert.Equal("RTX 3050|laptop", Row("card").Option.Id); Assert.Equal("", Row("card").Warning);
            Row("mode").Option = Row("mode").Options.Single(o => o.Id == "latency");
            vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Single(asked); Assert.Empty(nv.Set_); Assert.False(Directory.Exists(Path.Combine(dir, "nip")));
            answer = true; vm.Actions[0].Command.Execute(null); await vm.Current;
            Assert.Equal(1u, nv.Set_[0x007BA09E]); Assert.Single(Directory.GetFiles(Path.Combine(dir, "nip"), "*.nip")); Assert.Equal(ToolState.Good, Row("mine").StateKind);
            Assert.Equal(4, vm.Actions.Count); vm.Actions[3].Command.Execute(null); await vm.Current; Assert.Empty(nv.Set_); Assert.Equal(3, vm.Actions.Count);
        }

        [Fact] public async Task Page_always_finds_the_files_and_the_one_in_use()
        {
            var nv = new FakeNvidia(); var folder = Path.Combine(dir, "nip"); Directory.CreateDirectory(folder); var mine = Card("RTX 3050|laptop");
            NvidiaProfilesViewModel Page()
            {
                var ctx = new CliContext { NvidiaProfile = new NvidiaProfileStore(nv, File_), Gpus = () => new[] { new GpuCard { Name = "NVIDIA GeForce RTX 3050 Laptop GPU", Vendor = "nvidia" } }, System = new SystemInfo(26100, true, new List<string> { "nvidia" }) };
                return new NvidiaProfilesViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), new OperationRunner(null), _ => true, null, folder);
            }
            File.WriteAllBytes(Path.Combine(folder, "a latency.nip"), NvidiaProfiles.Nip(mine, "latency")); // another name, as saved in another language
            File.WriteAllBytes(Path.Combine(folder, "b quality.nip"), NvidiaProfiles.Nip(mine, "quality"));
            File.WriteAllText(Path.Combine(folder, "broken.nip"), "<x"); File.WriteAllText(Path.Combine(folder, "other.nip"), "<ArrayOfProfile/>");
            foreach (var mode in NvidiaProfiles.Modes)
            {
                new NvidiaProfileStore(nv, File_).Apply(mine, mode);
                var vm = Page(); vm.OnShown(); await vm.Current;
                Assert.Equal(mode, vm.Rows.Single(r => r.Id == "mode").Option.Id); Assert.Equal(ToolState.Good, vm.Rows.Single(r => r.Id == "mine").StateKind);
                var files = vm.Rows.Where(r => r.Id?.StartsWith("file:") == true).ToList(); Assert.Equal(new[] { "a latency", "b quality" }, files.Select(f => f.Title));
                Assert.Equal(new[] { mode == "latency", mode == "quality" }, files.Select(f => f.StateKind == ToolState.Good)); Assert.All(files, f => Assert.Equal(f.StateKind == ToolState.Good ? 0 : 1, f.Actions.Count));
            }
            // Put in the driver with NVIDIA Profile Inspector, or OpTicX lost its own note: told by what the driver holds.
            File.Delete(File_); var again = Page(); again.OnShown(); await again.Current;
            Assert.Equal("quality", again.Rows.Single(r => r.Id == "mode").Option.Id); Assert.Equal(ToolState.Good, again.Rows.Single(r => r.Id == "mine").StateKind); Assert.Equal(3, again.Actions.Count);
            again.Rows.Single(r => r.Id == "file:a latency.nip").Actions[0].Command.Execute(null); await again.Current; Assert.Equal(1u, nv.Set_[0x007BA09E]); Assert.Equal(4, again.Actions.Count);
        }

        // The folder is Downloads: anyone may have written what is in it, and the app runs as administrator.
        [Fact] public async Task Page_leaves_out_unsafe_huge_and_locked_files_and_keeps_the_rest()
        {
            var folder = Path.Combine(dir, "nip"); Directory.CreateDirectory(folder); var mine = Card("RTX 3050|laptop");
            string At(string n) => Path.Combine(folder, n + ".nip");
            var good = NvidiaProfiles.Nip(mine, "latency"); var text = File.ReadAllText(Written(At("z good"), good));
            var body = text.Substring(text.IndexOf("?>") + 2); // without the header, so what goes before is still valid XML
            Assert.False(string.IsNullOrWhiteSpace(body));
            File.WriteAllText(At("a outside"), "<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///C:/Windows/win.ini\">]>" + body);
            File.WriteAllText(At("b bomb"), "<!DOCTYPE x [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;\">]>" + body);
            File.WriteAllText(At("c huge"), "<!--" + new string('x', 4_100_000) + "-->" + body);
            File.WriteAllText(At("d plain"), body);
            using (new FileStream(Written(At("e locked"), good), FileMode.Open, FileAccess.Read, FileShare.None)) // still downloading
            {
                var ctx = new CliContext { NvidiaProfile = new NvidiaProfileStore(new FakeNvidia(), File_), Gpus = () => new[] { new GpuCard { Name = "NVIDIA GeForce RTX 3050 Laptop GPU", Vendor = "nvidia" } }, System = new SystemInfo(26100, true, new List<string> { "nvidia" }) };
                var vm = new NvidiaProfilesViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), new OperationRunner(null), _ => true, null, folder);
                vm.OnShown(); await vm.Current;
                Assert.Equal(new[] { "d plain", "z good" }, vm.Rows.Where(r => r.Id?.StartsWith("file:") == true).Select(r => r.Title));
            }
        }
        static string Written(string path, byte[] bytes) { File.WriteAllBytes(path, bytes); return path; }

        [Theory, InlineData("nvidia", true), InlineData("amd", false)]
        public void Menu_shows_the_page_only_with_an_nvidia_card(string vendor, bool shown)
        {
            var ctx = MainWindowSmokeTests.FakeCtx(dir); ctx.System = new SystemInfo(26100, false, new List<string> { vendor });
            Assert.Equal(shown, new MainViewModel(() => ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES"))).HasNvidia);
        }

        [Fact] public void Revert_all_takes_the_profile_off()
        {
            var nv = new FakeNvidia(); nv.Set_[0x1057EB71] = 5; var ctx = MainWindowSmokeTests.FakeCtx(dir); ctx.NvidiaProfile = new NvidiaProfileStore(nv, File_);
            ctx.NvidiaProfile.Apply(Card("RTX 4060"), "performance");
            Assert.Equal(0, OpTicX.Engine.Engine.Cli.Run(new[] { "--revert-all" }, ctx, new StringWriter()));
            Assert.Equal(5u, Assert.Single(nv.Set_).Value); Assert.False(File.Exists(File_));
        }

        [Fact] public void Every_line_has_its_text_in_every_language()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            var used = NvidiaProfiles.Cards.SelectMany(c => NvidiaProfiles.Modes.SelectMany(m => NvidiaProfilesViewModel.Lines(c, m))).Distinct().ToList();
            foreach (var f in Directory.GetFiles(Path.Combine(root.FullName, "src", "OpTicX.App", "Strings"), "*.xaml"))
            { var text = File.ReadAllText(f); Assert.All(used, k => Assert.Contains("\"Nip.L." + k + "\"", text)); }
        }
    }
}
