using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    /// <summary>A Radeon driver with the rules the real one has: Chill cannot live with Anti-Lag or Boost, and Super Resolution turns Chill and sharpening off.</summary>
    public class FakeRadeon : IRadeonDriver
    {
        public Dictionary<string, int> V = new Dictionary<string, int> { ["antilag"] = 0, ["chill"] = 1, ["boost"] = 0, ["rsr"] = 0, ["esync"] = 0, ["vsync"] = 1, ["limit"] = 141, ["mlaa"] = 0, ["aniso"] = 0, ["tess"] = 0, ["sharpen"] = 1, ["frames"] = 0 };
        public HashSet<string> Refuses = new HashSet<string>();
        public int Cleared;
        public bool Available { get; set; } = true;
        public RadeonState Read() => new RadeonState { Name = "AMD Radeon RX 7800 XT", Values = new Dictionary<string, int>(V), MinFps = 15, MaxFps = 1000 };
        public void Set(IEnumerable<KeyValuePair<string, int>> values)
        {
            foreach (var s in values)
            {
                if (!V.ContainsKey(s.Key) || Refuses.Contains(s.Key)) continue;
                V[s.Key] = s.Value;
                if (s.Value == 0) continue;
                if (s.Key == "chill") Off("antilag", "boost", "rsr"); else if (s.Key == "antilag" || s.Key == "boost") Off("chill"); else if (s.Key == "rsr") Off("chill", "sharpen");
            }
        }
        void Off(params string[] names) { foreach (var n in names) if (V.ContainsKey(n)) V[n] = 0; }
        public void ClearShaders() => Cleared++;
    }

    /// <summary>AMD's library made in memory: objects whose calls sit where AMD's headers put them.</summary>
    public class FakeAdlx
    {
        // Call names in the order of the C tables in AMD's headers (ISystem.h, I3DSettings.h, I3DSettings1.h; ADLX 2.0).
        static readonly Dictionary<string, string> Order = new Dictionary<string, string>
        {
            ["System"] = "GetHybridGraphicsType GetGPUs QueryInterface GetDisplaysServices GetDesktopsServices GetGPUsChangedHandling EnableLog Get3DSettingsServices GetGPUTuningServices GetPerformanceMonitoringServices TotalSystemRAM GetI2C",
            ["Cards"] = "Acquire Release QueryInterface Size Empty Begin End At Clear Remove_Back Add_Back At_GPUList Add_Back_GPUList",
            ["Gpu"] = "Acquire Release QueryInterface VendorId ASICFamilyType Type IsExternal Name DriverPath PNPString HasDesktops TotalVRAM VRAMType BIOSInfo DeviceId RevisionId SubSystemId SubSystemVendorId UniqueId",
            ["Services"] = "Acquire Release QueryInterface GetAntiLag GetChill GetBoost GetImageSharpening GetEnhancedSync GetWaitForVerticalRefresh GetFrameRateTargetControl GetAntiAliasing GetMorphologicalAntiAliasing GetAnisotropicFiltering GetTessellation GetRadeonSuperResolution GetResetShaderCache Get3DSettingsChangedHandling GetAMDFluidMotionFrames",
            ["Tuning"] = "Acquire Release QueryInterface GetGPUTuningChangedHandling IsAtFactory ResetToFactory IsSupportedAutoTuning IsSupportedPresetTuning IsSupportedManualGFXTuning IsSupportedManualVRAMTuning IsSupportedManualFanTuning IsSupportedManualPowerTuning GetAutoTuning GetPresetTuning GetManualGFXTuning GetManualVRAMTuning GetManualFanTuning GetManualPowerTuning",
            ["ManualPower"] = "Acquire Release QueryInterface GetPowerLimitRange GetPowerLimit SetPowerLimit IsSupportedTDCLimit GetTDCLimitRange GetTDCLimit SetTDCLimit GetPowerLimitDefault GetTDCLimitDefault",
            ["AntiLag"] = "Acquire Release QueryInterface IsSupported IsEnabled SetEnabled",
            ["Chill"] = "Acquire Release QueryInterface IsSupported IsEnabled GetFPSRange GetMinFPS GetMaxFPS SetEnabled SetMinFPS SetMaxFPS",
            ["Boost"] = "Acquire Release QueryInterface IsSupported IsEnabled GetResolutionRange GetResolution SetEnabled SetResolution",
            ["ImageSharpening"] = "Acquire Release QueryInterface IsSupported IsEnabled GetSharpnessRange GetSharpness SetEnabled SetSharpness",
            ["EnhancedSync"] = "Acquire Release QueryInterface IsSupported IsEnabled SetEnabled",
            ["WaitForVerticalRefresh"] = "Acquire Release QueryInterface IsSupported IsEnabled GetMode SetMode",
            ["FrameRateTargetControl"] = "Acquire Release QueryInterface IsSupported IsEnabled GetFPSRange GetFPS SetEnabled SetFPS",
            ["MorphologicalAntiAliasing"] = "Acquire Release QueryInterface IsSupported IsEnabled SetEnabled",
            ["AnisotropicFiltering"] = "Acquire Release QueryInterface IsSupported IsEnabled GetLevel SetEnabled SetLevel",
            ["Tessellation"] = "Acquire Release QueryInterface IsSupported GetMode GetLevel SetMode SetLevel",
            ["RadeonSuperResolution"] = "Acquire Release QueryInterface IsSupported IsEnabled SetEnabled GetSharpnessRange GetSharpness SetSharpness",
            ["ResetShaderCache"] = "Acquire Release QueryInterface IsSupported ResetShaderCache",
            ["AMDFluidMotionFrames"] = "Acquire Release QueryInterface IsSupported IsEnabled SetEnabled",
        };
        delegate int P0(IntPtr a); delegate int P1(IntPtr a, IntPtr b); delegate int P2(IntPtr a, IntPtr b, IntPtr c);
        delegate int Start(ulong version, IntPtr system, IntPtr mapping); delegate int Start1(ulong version, IntPtr system); delegate int Ver(IntPtr v); delegate int Stop();
        readonly List<Delegate> alive = new List<Delegate>();
        readonly Dictionary<string, IntPtr> objects = new Dictionary<string, IntPtr>();
        public readonly List<string> Wrong = new List<string>();
        public Dictionary<string, int> Mem = new Dictionary<string, int>(); // «Boost.on», «Tessellation.level»…
        public HashSet<string> Missing = new HashSet<string>();
        public bool Old; // a library from before the second start call and the newer half of the service
        public int Open, Stopped; public ulong Asked;

        [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr at, IntPtr size, uint type, uint protect);
        // .NET hands back the same delegate for its own pointers; one native jump in between makes it a real outside call.
        static IntPtr page; static int used = 4096;
        static readonly object gate = new object();
        internal IntPtr Fn(Delegate d)
        {
            alive.Add(d);
            lock (gate)
            {
                if (used + 16 > 4096) { page = VirtualAlloc(IntPtr.Zero, (IntPtr)4096, 0x3000, 0x40); used = 0; }
                var at = page + used; used += 16;
                Marshal.Copy(new byte[] { 0x48, 0xB8 }, 0, at, 2); Marshal.WriteIntPtr(at + 2, Marshal.GetFunctionPointerForDelegate(d)); Marshal.Copy(new byte[] { 0xFF, 0xE0 }, 0, at + 10, 2);
                return at;
            }
        }
        public IntPtr Entry(string name)
        {
            switch (name)
            {
                case "ADLXQueryFullVersion": return Fn(new Ver(v => { Marshal.WriteInt64(v, Old ? 1L << 48 | 2L << 32 : 3L << 48); return 0; }));
                case "ADLXInitialize2": return Old ? IntPtr.Zero : Fn(new Start((v, s, m) => { Asked = v; Marshal.WriteIntPtr(s, Obj("System")); Marshal.WriteIntPtr(m, IntPtr.Zero); return 0; }));
                case "ADLXInitialize": return Fn(new Start1((v, s) => { Asked = v; Marshal.WriteIntPtr(s, Obj("System")); return 0; }));
                case "ADLXTerminate": return Fn(new Stop(() => { Stopped++; return 0; }));
                default: return IntPtr.Zero;
            }
        }

        IntPtr Obj(string kind)
        {
            if (objects.TryGetValue(kind, out var o)) return o;
            var calls = Order[kind.Split('#')[0]].Split(' ');
            var table = Marshal.AllocHGlobal(calls.Length * 8); o = Marshal.AllocHGlobal(8); Marshal.WriteIntPtr(o, table);
            for (var i = 0; i < calls.Length; i++) Marshal.WriteIntPtr(table, i * 8, Call(kind, calls[i]));
            return objects[kind] = o;
        }

        IntPtr Give(string kind) { Open++; return Obj(kind); }
        int Get(string k) => Mem.TryGetValue(k, out var v) ? v : 0;

        IntPtr Call(string kind, string call)
        {
            Func<IntPtr, int> num = f => { Marshal.WriteInt32(f, 0); return 0; };
            if (call == "Release") return Fn(new P0(a => { Open--; return 0; }));
            if (call == "Size") return Fn(new P0(a => 2));
            if (call == "At_GPUList") return Fn(new P2((a, i, p) => { Marshal.WriteIntPtr(p, Give("Gpu#" + (int)i)); return 0; }));
            if (kind == "System" && call == "GetGPUs") return Fn(new P1((a, p) => { Marshal.WriteIntPtr(p, Give("Cards")); return 0; }));
            if (kind == "System" && call == "Get3DSettingsServices") return Fn(new P1((a, p) => { Marshal.WriteIntPtr(p, Give("Services")); return 0; }));
            if (kind == "System" && call == "GetGPUTuningServices") return Fn(new P1((a, p) => { Marshal.WriteIntPtr(p, Give("Tuning")); return 0; }));
            if (kind == "Tuning" && call == "IsSupportedManualPowerTuning") return Fn(new P2((a, g, p) => { if (g != Obj("Gpu#1")) Wrong.Add("card"); Marshal.WriteByte(p, (byte)(Missing.Contains("ManualPower") ? 0 : 1)); return 0; }));
            if (kind == "Tuning" && call == "GetManualPowerTuning") return Fn(new P2((a, g, p) => { if (g != Obj("Gpu#1")) Wrong.Add("card"); Marshal.WriteIntPtr(p, Give("ManualPower")); return 0; }));
            if (kind == "ManualPower")
            {
                if (call == "QueryInterface") return Fn(new P2((a, id, p) => { var n = Marshal.PtrToStringUni(id); var ok = n == "IADLXManualPowerTuning" || !Old && n == "IADLXManualPowerTuning1"; Marshal.WriteIntPtr(p, ok ? Give("ManualPower") : IntPtr.Zero); return ok ? 0 : 10; }));
                if (call == "GetPowerLimitRange") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, -10); Marshal.WriteInt32(p, 4, 15); Marshal.WriteInt32(p, 8, 1); return 0; }));
                if (call == "GetPowerLimit") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, Get("power")); return 0; }));
                if (call == "SetPowerLimit") return Fn(new P1((a, v) => { Mem["power"] = unchecked((int)(long)v); return 0; }));
                if (call == "GetPowerLimitDefault") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, 0); return 0; }));
            }
            if (kind.StartsWith("Gpu#"))
            {
                if (call == "Type") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, kind == "Gpu#0" ? 1 : 2); return 0; })); // the first is the one inside the processor
                if (call == "Name") return Fn(new P1((a, p) => { Marshal.WriteIntPtr(p, Marshal.StringToHGlobalAnsi(kind == "Gpu#0" ? "AMD Radeon(TM) Graphics" : "AMD Radeon RX 9070 XT")); return 0; }));
            }
            if (kind == "Services")
            {
                if (call == "QueryInterface") return Fn(new P2((a, id, p) => { var ok = !Old && Marshal.PtrToStringUni(id) == "IADLX3DSettingsServices1"; Marshal.WriteIntPtr(p, ok ? Give("Services") : IntPtr.Zero); return ok ? 0 : 10; }));
                var what = call.Substring(3);
                if (call == "GetRadeonSuperResolution" || call == "GetAMDFluidMotionFrames") return Fn(new P1((a, p) => { Marshal.WriteIntPtr(p, Give(what)); return 0; }));
                if (Order.ContainsKey(what)) return Fn(new P2((a, g, p) => { if (g != Obj("Gpu#1")) Wrong.Add("card"); Marshal.WriteIntPtr(p, Give(what)); return 0; }));
            }
            else if (call == "IsSupported") return Fn(new P1((a, p) => { Marshal.WriteByte(p, (byte)(Missing.Contains(kind) ? 0 : 1)); return 0; }));
            else if (call == "IsEnabled") return Fn(new P1((a, p) => { Marshal.WriteByte(p, (byte)Get(kind + ".on")); return 0; }));
            else if (call == "SetEnabled") return Fn(new P1((a, v) => { Mem[kind + ".on"] = (byte)(long)v; return 0; }));
            else if (call == "GetMode") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, Get(kind + ".mode")); return 0; }));
            else if (call == "SetMode") return Fn(new P1((a, v) => { Mem[kind + ".mode"] = unchecked((int)(long)v); return 0; }));
            else if (call == "GetLevel" || call == "GetFPS") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, Get(kind + ".level")); return 0; }));
            else if (call == "SetLevel" || call == "SetFPS") return Fn(new P1((a, v) => { Mem[kind + ".level"] = unchecked((int)(long)v); return 0; }));
            else if (call == "GetFPSRange") return Fn(new P1((a, p) => { Marshal.WriteInt32(p, 15); Marshal.WriteInt32(p, 4, 1000); Marshal.WriteInt32(p, 8, 1); return 0; }));
            else if (call == "ResetShaderCache") return Fn(new P0(a => { Mem["cleared"] = 1; return 0; }));
            return Fn(new P2((a, b, c) => { Wrong.Add(kind + "." + call); return 3; })); // a call the app has no business making
        }
    }

    public class RadeonTests : IDisposable
    {
        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-rad-" + Guid.NewGuid().ToString("N"));
        string File_ => Path.Combine(dir, "radeon.txt");
        public RadeonTests() { Directory.CreateDirectory(dir); System.Threading.SynchronizationContext.SetSynchronizationContext(null); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

        [Theory, InlineData(false), InlineData(true)]
        public void Every_setting_reaches_the_call_amd_gives_it(bool old)
        {
            var lib = new FakeAdlx { Old = old }; var d = new RadeonDriver(lib.Entry);
            Assert.True(d.Available); var s = d.Read();
            Assert.Equal("AMD Radeon RX 9070 XT", s.Name); Assert.Equal(1000, s.MaxFps); // the card with its own memory, not the one inside the processor
            Assert.Equal(RadeonProfiles.Names.Where(n => !old || n != "frames").OrderBy(n => n), s.Values.Keys.OrderBy(n => n)); Assert.All(s.Values.Values, v => Assert.Equal(0, v));
            var want = new Dictionary<string, int> { ["antilag"] = 1, ["chill"] = 1, ["boost"] = 1, ["sharpen"] = 1, ["esync"] = 1, ["mlaa"] = 1, ["rsr"] = 1, ["frames"] = 1, ["vsync"] = 3, ["limit"] = 141, ["aniso"] = 16, ["tess"] = 108 };
            if (old) want.Remove("frames");
            foreach (var w in want)
            {
                lib.Mem.Clear(); d.Set(new[] { w });
                var now = d.Read().Values; Assert.Equal(w.Value, now[w.Key]); Assert.All(now.Where(x => x.Key != w.Key), x => Assert.Equal(0, x.Value)); // this one and no other
                d.Set(new[] { new KeyValuePair<string, int>(w.Key, 0) }); Assert.Equal(0, d.Read().Values[w.Key]);
            }
            d.Set(new[] { new KeyValuePair<string, int>("tess", 1) }); Assert.Equal(1, d.Read().Values["tess"]);
            d.ClearShaders(); Assert.Equal(1, lib.Mem["cleared"]);
            Assert.Empty(lib.Wrong); Assert.Equal(0, lib.Open); Assert.True(lib.Stopped > 0); // everything asked for is given back
            Assert.Equal(old ? 1UL << 48 | 2UL << 32 : 2UL << 48 | 125, lib.Asked);
        }

        [Fact] public void What_the_card_does_not_have_is_not_offered()
        {
            var lib = new FakeAdlx(); lib.Missing.Add("Boost"); lib.Missing.Add("Tessellation"); var d = new RadeonDriver(lib.Entry);
            var v = d.Read().Values; Assert.DoesNotContain("boost", v.Keys); Assert.DoesNotContain("tess", v.Keys);
            d.Set(new[] { new KeyValuePair<string, int>("boost", 1) }); Assert.DoesNotContain("Boost.on", lib.Mem.Keys); Assert.Equal(0, lib.Open);
            var none = new RadeonDriver(_ => IntPtr.Zero); Assert.False(none.Available); Assert.Throws<InvalidOperationException>(() => none.Read());
        }

        [Fact] public void Profiles_go_on_switch_and_come_off()
        {
            var amd = new FakeRadeon(); var before = new Dictionary<string, int>(amd.V); var store = new RadeonStore(amd, File_);
            foreach (var m in RadeonProfiles.Modes)
            {
                Assert.Empty(store.Apply(m)); Assert.All(RadeonProfiles.Settings(m), s => Assert.Equal(s.Value, amd.V[s.Key]));
                Assert.Equal(m, store.Mode); store.Read(); Assert.Equal(0, store.Changed);
            }
            Assert.Equal(0, amd.V["sharpen"]); // Super Resolution turned it off by itself on the way
            var again = new RadeonStore(amd, File_); again.Read(); Assert.Equal("quality", again.Mode);
            again.Undo(); again.Forget(); Assert.Equal(before.OrderBy(x => x.Key), amd.V.OrderBy(x => x.Key)); Assert.False(File.Exists(File_));
        }

        [Fact] public void One_by_one_keeps_the_first_value_and_leaves_what_others_changed()
        {
            var amd = new FakeRadeon(); var store = new RadeonStore(amd, File_);
            Assert.True(store.Set("limit", 60)); Assert.True(store.Set("limit", 120)); Assert.Equal("", store.Mode);
            store.Undo(); Assert.Equal(141, amd.V["limit"]); store.Forget();
            store.Apply("latency"); store.Set("frames", 1); Assert.Equal("latency", store.Mode); // not one of the profile's
            store.Set("vsync", 3); Assert.Equal("", store.Mode);
            amd.V["limit"] = 90; store.Read(); Assert.Equal(1, store.Changed);
            store.Undo(); Assert.Equal(90, amd.V["limit"]); Assert.Equal(1, amd.V["vsync"]); Assert.Equal(1, amd.V["chill"]); Assert.Equal(0, amd.V["frames"]);
        }

        [Fact] public void A_refusal_is_told_and_a_failed_undo_keeps_the_way_back()
        {
            var amd = new FakeRadeon(); amd.Refuses.Add("boost"); amd.V.Remove("rsr"); var store = new RadeonStore(amd, File_);
            Assert.Equal("boost", Assert.Single(store.Apply("performance"))); // the one it lacks is not a refusal
            amd.Refuses.Add("limit"); Assert.Throws<InvalidOperationException>(() => store.Undo());
            amd.Refuses.Clear(); store.Undo(); Assert.Equal(0, amd.V["antilag"]); Assert.Equal(141, amd.V["limit"]);
            store.Forget(); amd.Available = false; Assert.Throws<InvalidOperationException>(() => store.Apply("latency")); Assert.False(File.Exists(File_));
        }

        CliContext Ctx(string cpu, IRegistry reg, params string[] gpus)
        {
            var c = MainWindowSmokeTests.FakeCtx(dir); c.System = new SystemInfo(26100, false, gpus.ToList()) { CpuName = cpu }; c.Registry = reg;
            c.Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "bm"), Path.Combine(dir, "bu")), t => new List<IChange>(), _ => true, _ => { }); return c;
        }
        Localizer Loc() => new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES"));

        [Fact] public async Task Page_asks_applies_changes_one_and_undoes()
        {
            var amd = new FakeRadeon(); var ctx = Ctx("", new FakeRegistry(), "amd"); ctx.Radeon = new RadeonStore(amd, File_); var answer = false; var before = new Dictionary<string, int>(amd.V);
            var vm = new RadeonProfilesViewModel(ctx, Loc(), new OperationRunner(null), _ => answer, null); vm.OnShown(); await vm.Current;
            ToolRow Row(string id) => vm.Rows.Single(r => r.Id == id);
            Assert.All(RadeonProfiles.Names, n => Assert.NotNull(Row(n).Option)); Assert.Equal(3, vm.Actions.Count);
            Row("mode").Option = Row("mode").Options.Single(o => o.Id == "performance");
            vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Equal(before, amd.V);
            answer = true; vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Equal(1, amd.V["boost"]); Assert.Equal(ToolState.Good, Row("card").StateKind);
            Row("vsync").Option = Row("vsync").Options.Single(o => o.Id == "2"); await vm.Current; Assert.Equal(2, amd.V["vsync"]);
            amd.Refuses.Add("esync"); Row("esync").Option = Row("esync").Options.Single(o => o.Id == "1"); await vm.Current;
            Assert.Equal("0", Row("esync").Option.Id); Assert.NotEqual("", Row("card").Warning); // the list shows what is really set
            vm.Actions[2].Command.Execute(null); await vm.Current; Assert.Equal(1, amd.Cleared);
            vm.Actions[3].Command.Execute(null); await vm.Current; Assert.Equal(before.OrderBy(x => x.Key), amd.V.OrderBy(x => x.Key)); Assert.Equal(3, vm.Actions.Count);
            amd.Available = false; vm.Actions[1].Command.Execute(null); await vm.Current; Assert.Equal("none", Assert.Single(vm.Rows).Id);
        }

        [Fact] public async Task Programs_offers_what_fits_and_improves_the_driver_once()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            var reg = new FakeRegistry(); reg.SetValue(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\RM", "DisplayName", "AMD Ryzen Master", RegistryValueKind.String);
            var amd = new FakeRadeon(); var ctx = Ctx("AMD Ryzen 7 9800X3D 8-Core Processor", reg, "amd"); ctx.Radeon = new RadeonStore(amd, File_); ctx.Winget = null; ctx.NvidiaProfile = null;
            ctx.Programs = OpTicX.Engine.Tools.ProgramList.Load(Path.Combine(root.FullName, "catalog-notes", "programs.yml"));
            var gone = new List<Page>(); var urls = new List<string>(); var answer = false; var told = 0;
            var vm = new ProgramsViewModel(ctx, Loc(), new OperationRunner(null), _ => answer, urls.Add, gone.Add, () => told++); vm.OnShown(); await vm.Current;
            ToolRow Row(string id) => vm.Rows.SingleOrDefault(r => r.Id == id);
            Assert.Null(Row("Orbmu2k.nvidiaProfileInspector")); Assert.Null(Row("Intel.PerformancePackage")); // not this PC's
            Assert.Equal(ToolState.Good, Row("AMD.Software").StateKind); Assert.False(Row("AMD.Software").HasCheck);
            Assert.Equal(ToolState.Good, Row("AMD.RyzenMaster").StateKind); Row("AMD.RyzenMaster").Actions[0].Command.Execute(null); Assert.Equal(Page.Ryzen, gone.Single());
            var before = new Dictionary<string, int>(amd.V);
            Row("tune").Actions[0].Command.Execute(null); await vm.Current; Assert.Equal(before, amd.V); // it asks
            answer = true; Row("tune").Option = Row("tune").Options.Single(o => o.Id == "performance");
            Row("tune").Actions[0].Command.Execute(null); await vm.Current;
            Assert.Equal(1, amd.V["boost"]); Assert.Equal("performance", ctx.Radeon.Mode); Assert.Equal(1, told); Assert.Null(Row("tune")); // done: not offered again
            ctx.Radeon.Undo(); Assert.Equal(before.OrderBy(x => x.Key), amd.V.OrderBy(x => x.Key)); ctx.Radeon.Forget();
            amd.Available = false; vm.OnShown(); var again = new ProgramsViewModel(ctx, Loc(), new OperationRunner(null), _ => true, urls.Add, gone.Add); again.OnShown(); await again.Current;
            var get = again.Rows.Single(r => r.Id == "AMD.Software"); Assert.Equal(ToolState.Bad, get.StateKind); get.Actions.Single().Command.Execute(null); Assert.StartsWith("https://www.amd.com/", urls.Single());
        }

        [Theory, InlineData(0), InlineData(5)]
        public async Task Installing_the_nvidia_tool_also_improves_the_driver(int code)
        {
            var nv = new FakeNvidia(); var ctx = Ctx("", new FakeRegistry(), "nvidia"); ctx.Radeon = null; ctx.NvidiaProfile = new NvidiaProfileStore(nv, Path.Combine(dir, "nv.txt"));
            ctx.Gpus = () => new List<GpuCard> { new GpuCard { Vendor = "nvidia", Name = "NVIDIA GeForce RTX 4070" } };
            ctx.Programs = new OpTicX.Engine.Tools.ProgramList { Items = { new OpTicX.Engine.Tools.ProgramItem { Id = "Orbmu2k.nvidiaProfileInspector", Name = "NPI", Publisher = "P", Url = "https://a.a", Group = "boost", For = "nvidia", What = new OpTicX.Engine.Catalog.LocalizedText { Es = "a", En = "a" } } } };
            var run = new InstallRunner { Code = code }; ctx.Winget = new OpTicX.Engine.Tools.Winget(run, "winget.exe");
            var asked = new List<string>(); var vm = new ProgramsViewModel(ctx, Loc(), new OperationRunner(null), t => { asked.Add(t); return true; }, null, null); vm.OnShown(); await vm.Current;
            vm.Rows.Single(r => r.Id?.StartsWith("Orbmu2k") == true).IsChecked = true; vm.Actions[0].Command.Execute(null); await vm.Current;
            Assert.Single(asked); Assert.Equal(code == 0 ? "latency" : null, ctx.NvidiaProfile.Mode); Assert.Equal(code == 0, nv.Set_.Count > 0); // nothing is touched if it did not install
        }

        class InstallRunner : ICommandRunner { public int Code; public CommandResult Run(string exe, string args) => new CommandResult { ExitCode = args.Contains("install --id") ? Code : 0, Output = "" }; }

        const string Prefs = VCache.Service + @"\Preferences";
        [Fact] public async Task Ryzen_with_two_blocks_chooses_per_game_and_goes_back()
        {
            var reg = new FakeRegistry(); reg.SetValue(VCache.Service, "Start", 3, RegistryValueKind.DWord); reg.SetValue(Prefs, "DefaultType", 0, RegistryValueKind.DWord);
            reg.SetValue(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\AMD_Chipset_IODrivers", "DisplayName", "AMD_Chipset_Drivers", RegistryValueKind.String);
            reg.SetValue(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\AMD_Chipset_IODrivers", "DisplayVersion", "7.06.02.123", RegistryValueKind.String);
            var ctx = Ctx("AMD Ryzen 9 9950X3D 16-Core Processor", reg, "nvidia"); var gone = new List<Page>(); var answer = false;
            var vm = new RyzenViewModel(ctx, Loc(), new OperationRunner(null), _ => answer, null, gone.Add, () => @"D:\Juegos\Uno\uno.exe"); vm.OnShown(); await vm.Current;
            ToolRow Row(string id) => vm.Rows.SingleOrDefault(r => r.Id == id);
            Assert.Equal(ToolState.Good, Row("chipset").StateKind); Assert.Equal(ToolState.Good, Row("cache").StateKind); Assert.Equal(ToolState.Warn, Row("gamebar").StateKind); Assert.Equal(ToolState.Warn, Row("balanced").StateKind);
            Row("balanced").Actions.Single().Command.Execute(null); Assert.Equal(Page.Power, gone.Single());
            Row("general").Option = Row("general").Options.Single(o => o.Id == "1"); await vm.Current; Assert.Equal(0, reg.GetValue(Prefs, "DefaultType")); Assert.Equal("auto", Row("general").Option.Id);
            answer = true; Row("general").Option = Row("general").Options.Single(o => o.Id == "1"); await vm.Current; Assert.Equal(1, reg.GetValue(Prefs, "DefaultType"));
            vm.Actions[0].Command.Execute(null); await vm.Current;
            Assert.Equal("uno.exe", reg.GetValue(Prefs + @"\App\uno.exe", "EndsWith")); Assert.Equal(1, reg.GetValue(Prefs + @"\App\uno.exe", "Type"));
            Row("uno.exe").Option = Row("uno.exe").Options.Single(o => o.Id == "0"); await vm.Current; Assert.Equal(0, reg.GetValue(Prefs + @"\App\uno.exe", "Type"));
            Row("uno.exe").Actions.Single().Command.Execute(null); await vm.Current; Assert.Null(Row("uno.exe")); Assert.Empty(reg.GetValueNames(Prefs + @"\App\uno.exe"));
            // Undo everything also takes these back.
            vm.Actions[0].Command.Execute(null); await vm.Current; ctx.Radeon = new RadeonStore(new FakeRadeon(), File_); ctx.Radeon.Apply("latency");
            Assert.Equal(0, OpTicX.Engine.Engine.Cli.Run(new[] { "--revert-all" }, ctx, new StringWriter()));
            Assert.Equal(0, reg.GetValue(Prefs, "DefaultType")); Assert.Empty(reg.GetValueNames(Prefs + @"\App\uno.exe")); Assert.False(File.Exists(File_));
        }

        [Theory]
        [InlineData("AMD Ryzen 9 7950X3D 16-Core Processor", true, true), InlineData("AMD Ryzen 9 9955HX3D 16-Core Processor", true, true), InlineData("AMD Ryzen 9 9950X3D2 16-Core Processor", true, false)]
        [InlineData("AMD Ryzen 7 9800X3D 8-Core Processor", true, false), InlineData("AMD Ryzen 5 5600 6-Core Processor", true, false), InlineData("Intel(R) Core(TM) i7-14700K", false, false), InlineData(null, false, false)]
        public void Knows_which_ryzen_it_is(string cpu, bool ryzen, bool two)
        {
            Assert.Equal(ryzen, RyzenState.Is(cpu)); Assert.Equal(two, RyzenState.TwoBlocks(cpu));
            var ctx = Ctx(cpu, new FakeRegistry(), ryzen ? "amd" : "nvidia"); var main = new MainViewModel(() => ctx, Loc());
            Assert.Equal(ryzen, main.HasRyzen); Assert.Equal(ryzen, main.HasRadeon);
        }

        [Fact] public void Every_setting_has_its_texts_in_every_language()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            foreach (var f in Directory.GetFiles(Path.Combine(root.FullName, "src", "OpTicX.App", "Strings"), "*.xaml"))
            {
                var text = File.ReadAllText(f);
                Assert.All(RadeonProfiles.Names, n => { Assert.Contains("\"Rad.S." + n + "\"", text); Assert.Contains("\"Rad.N." + n + "\"", text); });
                Assert.All(RadeonProfiles.Modes, m => Assert.Contains("\"Rad.Mode." + m + "\"", text));
                foreach (var c in new[] { "chipset", "cache", "gamebar", "balanced" }) { Assert.Contains("\"Ryz." + c + ".Yes\"", text); Assert.Contains("\"Ryz." + c + ".No\"", text); }
            }
        }
    }
}
