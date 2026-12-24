using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

public class ToolPagesTests : IDisposable
{
    class Runner : ICommandRunner { public readonly List<string> Ran = new List<string>(); public int Code; public CommandResult Run(string exe, string args) { Ran.Add(exe + " " + args); return new CommandResult { ExitCode = Code, Output = "" }; } }
    class Services : IServiceList { public List<ServiceItem> Items = new List<ServiceItem>(); public IReadOnlyList<ServiceItem> List() => Items; }
    class Diag : IDiagnostics
    {
        public IReadOnlyList<ErrorGroup> Errors(int days) => new[] { new ErrorGroup { Kind = "gpu-reset", Count = 2, Last = new DateTime(2026, 1, 2) } };
        public IReadOnlyList<TimerSample> TimerTest() => new[] { new TimerSample { RequestedMs = 1, RealMs = 1, SleepMs = 1.9 }, new TimerSample { RequestedMs = 0.5, RealMs = 0.5, SleepMs = 1.4 } };
        public IReadOnlyList<DiskHealth> Disks() => new[] { new DiskHealth { Name = "SSD", Status = "warning" } };
        public IReadOnlyList<DriverProblem> Drivers() => new[] { new DriverProblem { Name = "Mic of " + Environment.UserName, Code = 28 } };
    }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-pages-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry reg = new FakeRegistry();
    readonly Runner run = new Runner();
    readonly Services services = new Services();
    readonly CliContext ctx;
    readonly List<string> asked = new List<string>();
    bool answer = true;

    public ToolPagesTests()
    {
        Directory.CreateDirectory(dir);
        ctx = new CliContext
        {
            Catalog = new Catalog { Tweaks = new List<TweakDefinition>() }, Registry = reg, Commands = run, Services = services, Diagnostics = new Diag(), LogFile = Path.Combine(dir, "log.txt"),
            Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), _ => new List<IChange>(), _ => true, _ => { }),
        };
        SynchronizationContext.SetSynchronizationContext(null);
    }
    public void Dispose() => Directory.Delete(dir, true);
    Localizer Loc() => new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES"));
    bool Ask(string t) { asked.Add(t); return answer; }
    static async Task Show(ToolPageViewModel vm) { vm.OnShown(); await vm.Current; }

    [Fact]
    public async Task Disks_ShowsTheGroupsOfTheDisksFound_AndOptimizesOrTestsOne()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
        Assert.Contains("no-hdd-system", ctx.Catalog.Tweaks.Single(t => t.Id == "sysmain-off").Conditions); // profiles leave SysMain on when Windows is on an HDD
        var disks = new List<DiskInfo> { new DiskInfo { Number = 0, Model = "WDC", Bytes = 500_000_000_000, Kind = "hdd", Letters = { "C" }, System = true, Health = 0, Hours = 41000 } };
        ctx.Disks = () => disks;
        var optimized = new List<string>(); ctx.OptimizeDisk = l => { optimized.Add(l); return true; };
        ctx.TestDisk = f => new SpeedResult { ReadMBs = 120, WriteMBs = 110, RandomMBs = 0.6 };
        var loc = Loc(); var runner = new OperationRunner(null);
        var rows = ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner)).ToList();
        CatalogSliceViewModel Make() => new CatalogSliceViewModel(Page.Disks, rows, ctx, loc, runner, Ask);

        var vm = Make(); await vm.Detecting;
        Assert.Equal("Disks.SystemHdd", vm.CardsTitle);
        Assert.Equal(new[] { "Disks.Group.common", "Disks.Group.hdd" }, vm.Groups.Select(g => g.Title));
        var card = Assert.Single(vm.DiskCards);
        Assert.Equal("Disks.Kind.hdd", card.Kind); Assert.False(card.HasWarning);
        answer = false; await vm.OptimizeAsync(disks[0], "C"); Assert.Empty(optimized);
        answer = true; await vm.OptimizeAsync(disks[0], "C"); Assert.Equal(new[] { "C" }, optimized);
        await vm.TestAsync(disks[0], "C", card); Assert.Equal("Disks.Speed", card.Speed);

        disks.Add(new DiskInfo { Number = 1, Kind = "nvme", Letters = { "D" }, Health = 0, Wear = 95 });
        vm = Make(); await vm.Detecting;
        Assert.Equal(new[] { "Disks.Group.common", "Disks.Group.hdd", "Disks.Group.ssd", "Disks.Group.nvme" }, vm.Groups.Select(g => g.Title));
        Assert.True(vm.DiskCards[1].HasWarning); // 95 % worn
        Assert.Equal("Disks.Disk", vm.DiskCards[1].Name);
    }

    [Theory, InlineData("12th Gen Intel(R) Core(TM) i5-12450H", "nvidia", 5), InlineData("AMD Ryzen 7 9800X3D 8-Core Processor", "amd", 1), InlineData(null, "intel", 6)]
    public void Info_HoldsEveryCardWithoutSwitch_OfThisPcsBrands(string cpu, string gpu, int processor)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
        ctx.System = new SystemInfo(26100, false, new List<string> { gpu }) { CpuName = cpu };
        var loc = Loc(); var runner = new OperationRunner(null);
        var rows = ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner)).ToList();
        var vm = new CatalogSliceViewModel(Page.Info, rows, ctx, loc, runner, Ask);
        Assert.Equal(rows.Count(r => r.IsInfo), vm.Rows.Count);
        var shown = vm.Groups.SelectMany(g => g.Rows).ToList();
        Assert.All(shown, r => Assert.False(r.HasSwitch));
        Assert.Equal(processor, vm.Groups.Single(g => g.Title == "Info.Group.processor").Rows.Count);
        // Only other brands are left out.
        Assert.All(vm.Rows.Except(shown), r => Assert.NotEmpty(r.Tweak.Conditions));
        foreach (var p in Enum.GetValues(typeof(Page)).Cast<Page>().Where(p => p != Page.Info && p != Page.Services))
            Assert.DoesNotContain(rows, r => r.IsInfo && CatalogSliceViewModel.Belongs(p, r));
    }

    class ApoFake : OpTicX.Engine.Hardware.IApoSource { public OpTicX.Engine.Hardware.ApoState S; public OpTicX.Engine.Hardware.ApoState Read() => S; }
    class Uefi : OpTicX.Engine.Hardware.IFirmwareSource { public OpTicX.Engine.Hardware.FirmwareInfo Read() => new OpTicX.Engine.Hardware.FirmwareInfo { Uefi = true, BoardMaker = "HP" }; }

    [Fact]
    public async Task IntelApo_ShowsWhatIsMissing_AndLeadsToIt()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog")); ctx.Firmware = new Uefi();
        void Cpu(string name) => ctx.System = new SystemInfo(26200, false, new List<string>()) { CpuName = name };
        ToolRow Row(ToolPageViewModel p, string id) => p.Rows.SingleOrDefault(r => r.Id == id);
        Cpu("AMD Ryzen 7 9800X3D 8-Core Processor"); Assert.False(IntelApoViewModel.Offers(ctx));
        Cpu(null); Assert.False(IntelApoViewModel.Offers(ctx));
        Cpu("12th Gen Intel(R) Core(TM) i5-12450H"); Assert.True(IntelApoViewModel.Offers(ctx));

        var fake = new ApoFake { S = new OpTicX.Engine.Hardware.ApoState { Framework = true, FastCores = 4 } }; ctx.Apo = fake;
        var opened = new List<string>(); var loc = Loc();
        var vm = new IntelApoViewModel(ctx, loc, new OperationRunner(null), Ask, opened.Add); await Show(vm);
        Assert.Equal("Apo.Cpu.Limited", Row(vm, "cpu").State); Assert.NotEqual("", Row(vm, "cpu").Warning);
        Assert.Equal("Apo.NotFound", Row(vm, "driver").State); Assert.Null(Row(vm, "binary")); Assert.Empty(Row(vm, "on").Actions);
        Row(vm, "driver").Actions.Single().Command.Execute(null); Assert.Equal("ms-settings:windowsupdate", opened.Last());
        Row(vm, "app").Actions.Single().Command.Execute(null); Assert.StartsWith("https://www.intel.com/", opened.Last());
        Assert.Equal("Apo.Unsure", Row(vm, "bios").State); // the framework alone does not prove DTT is on
        // The restart asks first.
        answer = false; Row(vm, "bios").Actions.Single().Command.Execute(null); Assert.DoesNotContain(run.Ran, c => c.Contains("/fw"));
        answer = true; Row(vm, "bios").Actions.Single().Command.Execute(null); Assert.Contains(run.Ran, c => c.Contains("/r /fw"));

        // Everything in place: only the app is left to open.
        Cpu("Intel(R) Core(TM) Ultra 7 270K Plus");
        fake.S = new OpTicX.Engine.Hardware.ApoState { Dtt = true, DttVersion = new Version(9, 1, 10011, 2963), AppId = "Intel.App_x!App", FastCores = 8 };
        vm = new IntelApoViewModel(ctx, loc, new OperationRunner(null), Ask, opened.Add); await Show(vm);
        Assert.Equal("Apo.Cpu.Yes", Row(vm, "cpu").State); Assert.Equal("", Row(vm, "cpu").Warning);
        foreach (var id in new[] { "bios", "driver", "app" }) { Assert.Equal(ToolState.Good, Row(vm, id).StateKind); Assert.Empty(Row(vm, id).Actions); }
        Assert.NotNull(Row(vm, "binary")); Row(vm, "on").Actions.Single().Command.Execute(null); Assert.Contains(run.Ran, c => c.Contains("shell:AppsFolder\\Intel.App_x!App"));
        fake.S = new OpTicX.Engine.Hardware.ApoState { Dtt = true, DttVersion = new Version(9, 0, 11000, 1) };
        vm = new IntelApoViewModel(ctx, loc, new OperationRunner(null), Ask, opened.Add); await Show(vm);
        Assert.Equal("Apo.Old", Row(vm, "driver").State);
    }

    [Theory, InlineData("Calculator|x!App\r\nIntel® Application Optimization|AppUp.Apo_1!App\r\n", "AppUp.Apo_1!App"), InlineData("Intel® Application Optimization|bad\" & calc", null), InlineData(null, null)]
    public void IntelApo_FindsTheApp(string lines, string id) => Assert.Equal(id, OpTicX.Engine.Hardware.WindowsApoSource.FindApp(lines));

    [Theory]
    [InlineData("intel-apo-info", "13th Gen Intel(R) Core(TM) i7-1365U", "No"), InlineData("intel-apo-info", "Intel(R) Core(TM) i5-14400F", "Limited"), InlineData("intel-apo-info", "Intel(R) Core(TM) Ultra 7 265F", "Limited"), InlineData("intel-apo-info", "Intel(R) Core(TM) Ultra 9 386H", "Yes")]
    [InlineData("intel-apo-info", "Intel(R) Core(TM) i7-14700K", "Yes"), InlineData("intel-apo-info", "12th Gen Intel(R) Core(TM) i5-12450H", "Limited"), InlineData("intel-apo-info", "Intel(R) Core(TM) Ultra 7 265K", "Yes"), InlineData("intel-apo-info", "Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz", "No")]
    [InlineData("intel-bot-info", "Intel(R) Core(TM) Ultra 7 270K Plus", "Yes"), InlineData("intel-bot-info", "Intel(R) Core(TM) Ultra 7 265K", "No")]
    [InlineData("intel-ultra200-info", "Intel(R) Core(TM) Ultra 5 245KF", "Yes"), InlineData("intel-ultra200-info", "Intel(R) Core(TM) Ultra 7 258V", "No")]
    [InlineData("intel-vmin-info", "13th Gen Intel(R) Core(TM) i5-13600K", "Yes"), InlineData("intel-vmin-info", "13th Gen Intel(R) Core(TM) i7-13700H", "No")]
    public void Info_KnowsTheProcessor(string id, string cpu, string fit)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        var t = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog")).Tweaks.Single(x => x.Id == id);
        Assert.Equal(fit, OpTicX.Engine.Engine.CpuFits.Of(t.Cpu, new SystemInfo(26100, false, new List<string>()) { CpuName = cpu }).ToString());
        Assert.DoesNotContain("(R)", OpTicX.Engine.Engine.CpuFits.Short(cpu)); Assert.DoesNotContain("Gen", OpTicX.Engine.Engine.CpuFits.Short(cpu)); Assert.DoesNotContain("@", OpTicX.Engine.Engine.CpuFits.Short(cpu));
    }

    [Fact]
    public void Featured_ShowsEveryGroup_AndNoSwitchForWhatWindowsBrings()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
        var loc = Loc(); var runner = new OperationRunner(null);
        var rows = ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner)).ToList();
        var vm = new CatalogSliceViewModel(Page.Featured, rows, ctx, loc, runner, Ask);
        Assert.Equal(new[] { "speed", "games", "system" }.Select(g => "Featured.Group." + g), vm.Groups.Select(g => g.Title));
        Assert.Equal(11, vm.Groups.Sum(g => g.Rows.Count));
        var low = vm.Rows.Single(r => r.Tweak.Id == "low-latency-shell-on");
        low.Show(new TweakReading { Status = RowStatus.Applied, FromWindows = true });
        Assert.False(low.HasSwitch); Assert.False(low.HasUndo); Assert.False(low.NeedsRestart); Assert.Equal("Featured.FromWindows", low.ReasonLine);
        low.Show(new TweakReading { Status = RowStatus.NotApplied });
        Assert.True(low.HasSwitch); Assert.True(low.NeedsRestart); Assert.Equal("", low.ReasonLine);
    }

    [Theory, InlineData("nvidia", "intel", "Graphics.Both"), InlineData("amd", null, "Graphics.OnlyIntegrated"), InlineData("intel", null, "Graphics.OnlyIntegrated")]
    public async Task Graphics_ShowsOnlyWhatFitsTheCards(string first, string second, string title)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
        var cards = new List<OpTicX.Engine.Hardware.GpuCard> { new OpTicX.Engine.Hardware.GpuCard { Name = "A", Vendor = first, Driver = "32.0.16.1714", MemoryBytes = 4154458112, Integrated = first != "nvidia" } };
        if (second != null) cards.Add(new OpTicX.Engine.Hardware.GpuCard { Name = "B", Vendor = second, Driver = "31.0.101.4502", Integrated = true });
        ctx.Gpus = () => cards;
        var loc = Loc(); loc.Resource = k => k == "Graphics.Driver" ? "driver {0}" : k; var runner = new OperationRunner(null);
        var rows = ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner)).ToList();
        var vm = new CatalogSliceViewModel(Page.Graphics, rows, ctx, loc, runner, Ask); await vm.Detecting;
        Assert.Equal(title, vm.CardsTitle); Assert.Equal(second != null, vm.CanChoose);
        Assert.Equal(first == "nvidia" ? "4 GB · driver 617.14" : "Graphics.Shared · driver 32.0.16.1714", vm.Cards[0].Note);
        foreach (var v in new[] { "nvidia", "amd", "intel" })
        {
            var has = v == first || v == second;
            Assert.Equal(has, vm.Groups.Any(g => g.Title == "Graphics.Group." + v));
            Assert.Equal(has, vm.Groups.SelectMany(g => g.Rows).Any(r => r.Tweak.Id.StartsWith(v + "-", StringComparison.Ordinal)));
        }
        Assert.All(vm.Groups, g => Assert.All(g.Rows, r => Assert.False(r.IsInfo)));
        // The catalog lists switches; what is only to read has its own page.
        var cat = new CatalogViewModel(ctx, loc, runner);
        Assert.All(cat.View.Cast<TweakRowViewModel>(), r => Assert.False(r.IsInfo));
    }

    [Fact]
    public async Task Services_LockedOnesOfferNothing_OthersAskAndCanGoBack()
    {
        foreach (var n in new[] { "RpcSs", "Fax" }) reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + n, "Start", 2, RegistryValueKind.DWord);
        services.Items.Add(new ServiceItem { Name = "RpcSs", DisplayName = "RPC", Start = "auto", Running = true, Level = ServiceLevel.Vital });
        services.Items.Add(new ServiceItem { Name = "Fax", DisplayName = "Fax", Start = "auto", Level = ServiceLevel.Unknown });
        var vm = new ServicesViewModel(ctx, Loc(), new OperationRunner(), Ask);
        await Show(vm);
        var rpc = vm.Rows.Single(r => r.Id == "RpcSs"); Assert.True(rpc.Locked); Assert.Null(rpc.Options); Assert.Empty(rpc.Actions);
        ToolRow Fax() => vm.Rows.Single(r => r.Id == "Fax");
        answer = false; Fax().Option = Fax().Options.Single(o => o.Id == "disabled"); await vm.Current;
        Assert.Empty(run.Ran); Assert.Equal("auto", Fax().Option.Id); // said no: the list shows the real value again
        answer = true; var row = Fax(); row.Option = row.Options.Single(o => o.Id == "disabled"); await vm.Current;
        Assert.Equal("sc.exe config \"Fax\" start= disabled", run.Ran.Single());
        reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\Fax", "Start", 4, RegistryValueKind.DWord);
        Fax().Actions.Single().Command.Execute(null); await vm.Current;
        Assert.Equal("sc.exe config \"Fax\" start= auto", run.Ran.Last()); Assert.Empty(Fax().Actions);
        vm.Search = "rp"; Assert.Equal("RpcSs", vm.Rows.Single().Id);
        vm.Search = ""; vm.SetFilter.Execute("protected"); Assert.Equal("RpcSs", vm.Rows.Single().Id);
    }

    [Fact]
    public void Presets_NeverIncludeAProtectedService_AndKeepWhatThePcUses()
    {
        Assert.All(ServicePresets.Names(true), n => { Assert.False(ServiceRules.IsVital(n)); Assert.False(ServiceRules.IsDefender(n)); Assert.NotNull(ServiceRules.Note(n, n)); });
        foreach (var n in new[] { "WlanSvc", "wuauserv", "UsoSvc", "BITS", "NgcSvc", "XblAuthManager", "GamingServices", "vgc", "hidserv" }) Assert.DoesNotContain(n, ServicePresets.Names(true));
        var all = ServicePresets.Names(true).Select(n => new ServiceItem { Name = n, DisplayName = n, Start = "manual" }).ToList();
        const string sys = @"HKLM\SYSTEM\CurrentControlSet\";
        Assert.Empty(ServicePresets.Plan(true, all, ServiceNeeds.Detect(reg, false)).Kept);
        Assert.Contains(ServicePresets.Plan(true, all, ServiceNeeds.Detect(reg, true)).Kept, s => s.Name == "SensorService");
        reg.SetValue(sys + @"Control\Print\Printers\Microsoft Print to PDF", "Name", "x", RegistryValueKind.String); Assert.False(ServiceNeeds.Detect(reg, false).Printer);
        reg.SetValue(sys + @"Control\Print\Printers\HP Desk", "Name", "x", RegistryValueKind.String); reg.SetValue(sys + @"Services\BTHUSB\Enum", "Count", 1, RegistryValueKind.DWord);
        reg.SetValue(sys + @"Control\Terminal Server", "fDenyTSConnections", 0, RegistryValueKind.DWord); reg.SetValue(sys + @"Services\Tcpip\Parameters", "Domain", "corp.local", RegistryValueKind.String);
        var kept = ServicePresets.Plan(true, all, ServiceNeeds.Detect(reg, false)).Kept.Select(s => s.Name).ToList();
        foreach (var n in new[] { "Spooler", "bthserv", "TermService", "LanmanServer", "RemoteRegistry" }) Assert.Contains(n, kept);
        Assert.DoesNotContain("DiagTrack", kept);
    }

    [Fact]
    public async Task Presets_ApplyAndGoBack_LeavingAloneWhatSomeoneElseChanged()
    {
        ctx.ServicePresetFile = Path.Combine(dir, "preset.txt"); ctx.System = new SystemInfo(26100, false, new List<string>());
        object Start(string n) => reg.GetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + n, "Start");
        var names = new[] { "Fax", "MapsBroker", "WerSvc", "RpcSs" };
        foreach (var n in names) reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + n, "Start", 3, RegistryValueKind.DWord);
        var sc = new ScRunner(reg); ctx.Commands = sc; ctx.Services = new RegistryServices(reg, names);
        ServiceSwitch.Set(ctx.Engine, reg, sc, "MapsBroker", "auto"); // the user's own change, made before
        var refreshed = 0; var vm = new ServicesViewModel(ctx, Loc(), new OperationRunner(), Ask, () => refreshed++);
        await Show(vm); var header = vm.Items[0];
        answer = false; vm.Presets[0].Apply.Execute(null); await vm.Current; Assert.Equal(3, Start("Fax")); Assert.False(vm.Presets[0].Active);
        answer = true; vm.Presets[0].Apply.Execute(null); await vm.Current;
        Assert.True(vm.Presets[0].Active); Assert.False(vm.Presets[1].Active); Assert.False(vm.Presets[0].CanApply); Assert.True(vm.Presets[0].CanUndo);
        Assert.Equal(4, Start("Fax")); Assert.Equal(4, Start("MapsBroker")); Assert.Equal(3, Start("WerSvc"));
        Assert.Same(header, vm.Items[0]); Assert.Equal(1 + names.Length, vm.Items.Count); Assert.Equal(1, refreshed);
        vm.Presets[1].Apply.Execute(null); await vm.Current; Assert.True(vm.Presets[1].Active);
        // Basic is part of Advanced: only the one in use says so, and undoing goes from its own card.
        Assert.False(vm.Presets[0].Active); Assert.NotEqual(vm.Presets[1].StateText, vm.Presets[0].StateText); Assert.False(vm.Presets[0].CanUndo); Assert.False(vm.Presets[0].CanApply);
        sc.Fail = "Fax"; vm.Presets[1].Undo.Execute(null); await vm.Current;
        Assert.Equal(3, Start("WerSvc")); Assert.Equal(4, Start("Fax")); Assert.True(vm.Presets[0].CanUndo); // the one that failed can be tried again
        sc.Fail = null; vm.Presets[0].Undo.Execute(null); await vm.Current;
        Assert.Equal(3, Start("Fax")); Assert.False(vm.Presets[0].CanUndo);
        Assert.Equal(4, Start("MapsBroker")); Assert.True(ServiceSwitch.CanUndo(ctx.Engine, "MapsBroker")); // its own row still offers the original
    }

    // sc.exe, as far as the registry is concerned.
    class ScRunner : ICommandRunner
    {
        readonly FakeRegistry reg; public string Fail;
        public ScRunner(FakeRegistry reg) { this.reg = reg; }
        public CommandResult Run(string exe, string args)
        {
            var m = System.Text.RegularExpressions.Regex.Match(args, "config \"(.+)\" start= (.+)");
            if (m.Groups[1].Value == Fail) return new CommandResult { ExitCode = 5, Output = "denied" };
            reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + m.Groups[1].Value, "Start", m.Groups[2].Value == "disabled" ? 4 : m.Groups[2].Value == "demand" ? 3 : 2, RegistryValueKind.DWord);
            return new CommandResult { Output = "" };
        }
    }
    class RegistryServices : IServiceList
    {
        readonly FakeRegistry reg; readonly string[] names;
        public RegistryServices(FakeRegistry reg, string[] names) { this.reg = reg; this.names = names; }
        public IReadOnlyList<ServiceItem> List() => WindowsServices.Build(names.Select(n => Tuple.Create(n, n, false)), reg);
    }

    [Fact]
    public void RevertAll_AlsoPutsBackServicesChangedFromThePage()
    {
        const string fax = @"HKLM\SYSTEM\CurrentControlSet\Services\Fax";
        reg.SetValue(fax, "Start", 2, RegistryValueKind.DWord);
        ServiceSwitch.Set(ctx.Engine, reg, run, "Fax", "disabled"); reg.SetValue(fax, "Start", 4, RegistryValueKind.DWord);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        ctx.Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
        var o = new StringWriter(); var rc = Cli.Run(new[] { "--revert-all" }, ctx, o); Assert.Equal("0", rc + o.ToString());
        Assert.Equal("sc.exe config \"Fax\" start= auto", run.Ran.Last()); Assert.Empty(ctx.Engine.SavedKeys(Scope.Machine, "service:"));
    }

    [Fact]
    public async Task Cleanup_CompactsWindows_AfterAsking_AndCanUndoIt()
    {
        var run = new Runner(); var on = false; long free = 50L << 30;
        ctx.WindowsSize = new WindowsSize(run, () => on, () => free);
        ctx.CleanAreas = new[] { new CleanArea { Id = "temp", Scan = () => new CleanResult(), Clean = () => new CleanResult() } };
        var vm = new CleanupViewModel(ctx, Loc(), new OperationRunner(), Ask);
        await Show(vm);
        ToolRow Row(string id) => vm.Rows.Single(r => r.Id == id);
        answer = false; Row("compact").Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(run.Ran);
        answer = true; Row("compact").Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains("compact.exe /CompactOS:always", run.Ran[0]);
        Assert.Contains("no change", ctx.WindowsSize.Compact(true).Error); // the tool said yes and Windows did not do it
        on = true; vm.Actions[1].Command.Execute(null); await vm.Current; run.Ran.Clear();
        Row("compact").Actions[0].Command.Execute(null); await vm.Current; Assert.Contains("/CompactOS:never", run.Ran[0]);
        free = 3L << 30; vm.Actions[1].Command.Execute(null); await vm.Current; Assert.Empty(Row("compact").Actions); Assert.NotEqual("", Row("compact").Warning);
        run.Ran.Clear(); Row("store").Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains("/StartComponentCleanup", run.Ran[0]); Assert.DoesNotContain("ResetBase", run.Ran[0]); // installed updates can still be removed
    }

    [Fact]
    public async Task Cleanup_DeletesOnlyWhatIsChecked_AfterAsking()
    {
        var cleaned = new List<string>();
        CleanArea Area(string id, bool on, string blocked = null) => new CleanArea { Id = id, OnByDefault = on, Blocked = () => blocked, Scan = () => new CleanResult { Files = 2, Bytes = 1 << 20 }, Clean = () => { cleaned.Add(id); return new CleanResult { Files = 2, Bytes = 1 << 20 }; } };
        ctx.CleanAreas = new[] { Area("temp", true), Area("recycle", false), Area("updates", true, "Clean.Blocked.Restart") };
        var vm = new CleanupViewModel(ctx, Loc(), new OperationRunner(), Ask);
        vm.Actions[0].Command.Execute(null); Assert.Empty(asked); // nothing measured yet
        await Show(vm);
        answer = false; vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(cleaned); Assert.Single(asked);
        answer = true; vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Equal(new[] { "temp" }, cleaned);
        Assert.False(vm.Rows.Single(r => r.Id == "updates").HasCheck);
        vm.Rows.Single(r => r.Id == "temp").IsChecked = false; vm.Rows.Single(r => r.Id == "recycle").IsChecked = true;
        vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Equal(new[] { "temp", "recycle" }, cleaned);
    }

    [Fact]
    public async Task Programs_InstallsWhatIsChecked_AfterAcceptingTheLicences()
    {
        ctx.Programs = new ProgramList { Items = { new ProgramItem { Id = "A.A", Name = "A", Publisher = "P", Url = "https://a.a", Group = "tools", What = new LocalizedText { Es = "a", En = "a" } }, new ProgramItem { Id = "B.B", Name = "B", Publisher = "P", Url = "https://b.b", Group = "tools", What = new LocalizedText { Es = "b", En = "b" } } } };
        ctx.Winget = new Winget(run, "winget.exe");
        var vm = new ProgramsViewModel(ctx, Loc(), new OperationRunner(), Ask, _ => { });
        await Show(vm); run.Ran.Clear();
        vm.Actions[0].Command.Execute(null); Assert.Empty(asked);
        vm.Rows.Single(r => r.Id == "B.B").IsChecked = true;
        answer = false; vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(run.Ran);
        answer = true; vm.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains("--id B.B --exact", run.Ran.Single()); Assert.False(vm.Rows.Single(r => r.Id == "B.B").HasCheck);
        ctx.Winget = new Winget(run, null);
        var none = new ProgramsViewModel(ctx, Loc(), new OperationRunner(), Ask, _ => { }); await Show(none);
        Assert.Empty(none.Actions); Assert.All(none.Rows.Where(r => !r.IsHeader), r => { Assert.False(r.HasCheck); Assert.Single(r.Actions); });
    }

    [Fact]
    public async Task APageOpenedWhileSomethingRuns_LoadsWhenItEnds()
    {
        const string entry = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Zap";
        reg.SetValue(entry, "DisplayName", "Zap", Microsoft.Win32.RegistryValueKind.String);
        ctx.Uninstaller = new Uninstaller(reg, run, run, new OpTicX.Engine.Tests.UninstallerTests.FakeFiles(), OpTicX.Engine.Tests.UninstallerTests.Roots, Path.Combine(dir, "copy"));
        var gate = new TaskCompletionSource<bool>(); var held = true;
        var runner = new OperationRunner(async work => { if (held) { held = false; await gate.Task; } work(); });
        var other = runner.RunAsync(() => { });
        var vm = new ProgramsViewModel(ctx, Loc(), runner, Ask, _ => { });
        vm.OnShown(); vm.SetFilter.Execute("installed"); // both ask for a reading; the last one is what the user sees
        Assert.Equal("Tool.Waiting", vm.Message); Assert.DoesNotContain(vm.Rows, r => r.Id == entry);
        gate.SetResult(true); await other;
        for (var i = 0; i < 300 && !vm.Rows.Any(r => r.Id == entry); i++) await Task.Delay(10); // it starts by itself, a moment later
        await vm.Current;
        Assert.Contains(vm.Rows, r => r.Id == entry); Assert.Equal("", vm.Message);
    }

    [Fact]
    public async Task Programs_Installed_UninstallsThenRemovesTheLeftoversTicked()
    {
        const string entry = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Zap";
        var files = new OpTicX.Engine.Tests.UninstallerTests.FakeFiles();
        reg.SetValue(entry, "DisplayName", "Zap", Microsoft.Win32.RegistryValueKind.String);
        reg.SetValue(entry, "InstallLocation", @"C:\PF\Zap", Microsoft.Win32.RegistryValueKind.String);
        reg.SetValue(entry, "UninstallString", @"C:\PF\Zap\u.exe", Microsoft.Win32.RegistryValueKind.String);
        reg.SetValue(@"HKCU\Software\Zap", "x", 1, Microsoft.Win32.RegistryValueKind.DWord);
        files.Text[@"C:\PF\Zap\u.exe"] = ""; files.Dirs.Add(@"C:\PF\Zap");
        ctx.Uninstaller = new Uninstaller(reg, run, run, files, OpTicX.Engine.Tests.UninstallerTests.Roots, Path.Combine(dir, "copy"));
        var vm = new ProgramsViewModel(ctx, Loc(), new OperationRunner(), Ask, _ => { });
        await Show(vm);
        vm.SetFilter.Execute("installed"); await vm.Current; run.Ran.Clear(); // the Store listing
        var zap = vm.Rows.Single(r => r.Id == entry);
        Assert.Equal(new[] { "Programs.Uninstall", "Programs.Force" }, zap.Actions.Select(a => a.Label)); Assert.True(vm.TabsOnTop);

        answer = false; zap.Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(run.Ran);
        answer = true; zap.Actions[0].Command.Execute(null); await vm.Current; // the uninstaller ran but Windows still lists it
        Assert.Equal(@"C:\PF\Zap\u.exe ", run.Ran.Single());
        zap = vm.Rows.Single(r => r.Id == entry);
        Assert.Equal("Programs.StillThere", zap.Warning);
        Assert.Equal(new[] { "Programs.Uninstall", "Programs.FindLeftovers", "Programs.Force" }, zap.Actions.Select(a => a.Label));

        reg.DeleteKey(entry); // it finished
        zap.Actions[1].Command.Execute(null); await vm.Current;
        Assert.Equal(new[] { @"C:\PF\Zap", @"HKCU\Software\Zap" }, vm.Rows.Where(r => r.HasCheck).Select(r => r.Id));
        Assert.Equal("Programs.RemoveLeftovers", vm.Actions[0].Label);
        vm.Rows.Single(r => r.Id == @"HKCU\Software\Zap").IsChecked = false;
        asked.Clear(); vm.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Single(asked);
        Assert.Equal(new[] { @"C:\PF\Zap" }, files.Recycled); Assert.NotEmpty(reg.GetValueNames(@"HKCU\Software\Zap"));
        Assert.Equal("Tool.Refresh", Assert.Single(vm.Actions).Label);
        Assert.DoesNotContain(vm.Rows, r => r.Id == entry);
    }

    [Fact]
    public async Task Repairs_AskFirst_AndShowTheResult()
    {
        ctx.Repairs = Repairs.All(run, run, reg); run.Code = 3;
        var vm = new RepairsViewModel(ctx, Loc(), new OperationRunner(), Ask, _ => { });
        await Show(vm);
        answer = false; vm.Rows.Single(r => r.Id == "disk-check").Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(run.Ran);
        answer = true; vm.Rows.Single(r => r.Id == "disk-check").Actions[0].Command.Execute(null); await vm.Current;
        var row = vm.Rows.Single(r => r.Id == "disk-check"); Assert.Equal(ToolState.Bad, row.StateKind); Assert.Equal("Repair.DiskErrors", row.Warning);
    }

    [Fact]
    public async Task GameGpu_AddsChangesAndRemoves()
    {
        string exe = null;
        var vm = new GameGpuViewModel(ctx, Loc(), new OperationRunner(), () => exe);
        await Show(vm); Assert.Equal("none", Assert.Single(vm.Rows).Id);
        vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(reg.GetValueNames(GameGpu.Root)); // cancelled
        exe = @"C:\Games\a.exe"; vm.Actions[0].Command.Execute(null); await vm.Current;
        var row = Assert.Single(vm.Rows); Assert.Equal("2", row.Option.Id); Assert.Equal("GameGpu.Missing", row.Warning);
        row.Option = row.Options[1]; await vm.Current;
        Assert.Equal("GpuPreference=1;", reg.GetValue(GameGpu.Root, exe));
        vm.Rows[0].Actions[0].Command.Execute(null); await vm.Current;
        Assert.Null(reg.GetValue(GameGpu.Root, exe)); Assert.Equal("none", Assert.Single(vm.Rows).Id);
    }

    [Fact]
    public async Task GameLatency_AddsChangesAndRemoves()
    {
        string exe = null;
        var vm = new GameLatencyViewModel(ctx, Loc(), new OperationRunner(), () => exe);
        await Show(vm); Assert.Equal("none", vm.Rows.Single(r => r.Id != "about").Id);
        vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Empty(reg.GetValueNames(GameLatency.Root)); // cancelled
        exe = @"C:\Games\a.exe"; vm.Actions[0].Command.Execute(null); await vm.Current;
        var row = vm.Rows.Single(r => r.Id == exe); Assert.Equal("both", row.Option.Id); Assert.Equal("GameLatency.Missing", row.Warning);
        Assert.Equal("SwapEffectUpgradeEnable=1;VRROptimizeEnable=1;", reg.GetValue(GameLatency.Root, exe));
        row.Option = row.Options.Single(o => o.Id == "flip"); await vm.Current;        // drops the variable-refresh flag
        Assert.Equal("SwapEffectUpgradeEnable=1;", reg.GetValue(GameLatency.Root, exe));
        vm.Rows.Single(r => r.Id == exe).Actions[0].Command.Execute(null); await vm.Current;
        Assert.Null(reg.GetValue(GameLatency.Root, exe)); Assert.DoesNotContain(vm.Rows, r => r.Id == exe);
    }

    [Fact]
    public async Task GpuTuning_AppliesPowerLimitAndResets()
    {
        var drv = new OpTicX.Engine.Tests.FakeGpuPower(); var yes = false;
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-gput-" + System.IO.Path.GetRandomFileName(), "gpu-power.txt");
        ctx.GpuPower = new OpTicX.Engine.Hardware.GpuTuningStore(drv, file);
        var vm = new GpuTuningViewModel(ctx, Loc(), new OperationRunner(), _ => yes);
        await Show(vm);
        var first = vm.Rows.Single(r => r.Id == "card"); first.Option = first.Options.Single(o => o.Id == "110"); await vm.Current;
        Assert.Equal(100, drv.Current); Assert.Equal("100", vm.Rows.Single(r => r.Id == "card").Option.Id); // said no: nothing moves
        yes = true;
        var card = vm.Rows.Single(r => r.Id == "card");
        Assert.Contains(card.Options, o => o.Id == "120");
        card.Option = card.Options.Single(o => o.Id == "115"); await vm.Current;
        Assert.Equal(115, drv.Current);
        Assert.Equal(115, ctx.GpuPower.Applied);
        vm.Actions[0].Command.Execute(null); await vm.Current;   // Reset sits first once something is applied
        Assert.Equal(100, drv.Current);
        Assert.Null(ctx.GpuPower.Applied);
    }

    OpTicX.Engine.Hardware.DefenderTuningStore DefStore(OpTicX.Engine.Tests.FakeDefender d) =>
        new OpTicX.Engine.Hardware.DefenderTuningStore(d, Path.Combine(Path.GetTempPath(), "opticx-defvm-" + Path.GetRandomFileName(), "defender-tune.txt"));

    [Fact]
    public async Task Defender_ShowsGonePage_WhenNoDefender()
    {
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, null); // ctx.Defender stays null
        await Show(vm);
        Assert.Contains(vm.Rows, r => r.Id == "gone");
        Assert.DoesNotContain(vm.Rows, r => r.Id == "opt");
    }

    [Fact]
    public async Task Defender_ShowsActiveStatus_Optimizes_AndUndoes()
    {
        var d = new OpTicX.Engine.Tests.FakeDefender();
        ctx.Defender = DefStore(d);
        answer = true;
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, () => { });
        await Show(vm);
        Assert.Equal(ToolState.Good, vm.Rows.Single(r => r.Id == "status").StateKind);  // Active
        Assert.Contains(vm.Rows, r => r.Id == "gain" || r.Id == "lose");
        vm.Rows.Single(r => r.Id == "opt").Actions[0].Command.Execute(null); await vm.Current;
        Assert.Equal(20, d.Prefs.ScanAvgCpuLoadFactor);
        Assert.True(ctx.Defender.Optimized);
        Assert.Equal(ToolState.Good, vm.Rows.Single(r => r.Id == "opt").StateKind); // optimized
        vm.Rows.Single(r => r.Id == "opt").Actions[0].Command.Execute(null); await vm.Current; // Undo
        Assert.Equal(50, d.Prefs.ScanAvgCpuLoadFactor);
        Assert.False(ctx.Defender.Optimized);
    }

    [Fact]
    public async Task Defender_ShowsErrorRow_WhenWindowsRejectsThePreference()
    {
        var d = new OpTicX.Engine.Tests.FakeDefender { OnApply = _ => false };
        ctx.Defender = DefStore(d);
        answer = true;
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, () => { });
        await Show(vm);
        vm.Rows.Single(r => r.Id == "opt").Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains(vm.Rows, r => r.Id == "err");          // the real failure is shown, not a fake success
        Assert.False(string.IsNullOrEmpty(vm.Rows.Single(r => r.Id == "err").Warning));
    }

    [Fact]
    public async Task Defender_AddsAndRemovesExclusion_FromTextBox()
    {
        var d = new OpTicX.Engine.Tests.FakeDefender();
        ctx.Defender = DefStore(d);
        answer = true;
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, () => { });
        await Show(vm);
        var input = vm.Rows.Single(r => r.Id == "excl-add");
        input.InputText = @"C:\OpTicXTest\MiJuego";
        input.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains(d.Added, p => p.EndsWith("MiJuego", StringComparison.OrdinalIgnoreCase));
        var row = vm.Rows.Single(r => r.Id.StartsWith("excl:"));
        row.Actions[0].Command.Execute(null); await vm.Current;   // Quitar
        Assert.Empty(d.Added);
    }

    [Fact]
    public async Task Defender_RejectsUnsafeExclusion_ShowsError_AndKeepsTypedText()
    {
        var d = new OpTicX.Engine.Tests.FakeDefender();
        ctx.Defender = DefStore(d);
        answer = true;
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, () => { });
        await Show(vm);
        var input = vm.Rows.Single(r => r.Id == "excl-add");
        input.InputText = @"C:\";
        input.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Empty(d.Added);                                   // the drive root was refused, not silently accepted
        Assert.Contains(vm.Rows, r => r.Id == "err");
        Assert.Equal(@"C:\", vm.Rows.Single(r => r.Id == "excl-add").InputText); // text survives the redraw
    }

    [Fact]
    public async Task Defender_PassiveWithOtherAntivirus_ReadsAsGood()
    {
        var d = new OpTicX.Engine.Tests.FakeDefender();
        d.Readings.RunningMode = "Passive";
        ctx.Defender = DefStore(d);
        var vm = new DefenderViewModel(ctx, Loc(), new OperationRunner(), Ask, () => { });
        await Show(vm);
        Assert.Equal(ToolState.Good, vm.Rows.Single(r => r.Id == "status").StateKind);
    }

    [Fact]
    public async Task UsbRate_AsksFirst_AndGoesBackUnlessKept()
    {
        using (var pc = new OpTicX.Engine.Tests.UsbPc())
        {
            var pad = pc.Add("pad", 2, 8, true, "pad"); ctx.UsbRates = pc.Rates; ctx.Engine = pc.Engine;
            string zip = null, opened = null; var point = false; ctx.CreateRestorePoint = (_, __) => point;
            var time = new TaskCompletionSource<int>();
            var vm = new UsbRateViewModel(ctx, Loc(), new OperationRunner(), Ask, u => opened = u, () => zip, null, null, () => time.Task);
            await Show(vm);
            ToolRow Row(string id) => vm.Rows.Single(r => r.Id == id);
            async Task Pick(string hz) { var r = Row(pad.Instance); r.Option = r.Options.Single(o => o.Id == hz); await vm.Current; }
            Row("driver").Actions[2].Command.Execute(null); Assert.Equal(UsbRateViewModel.DriverPage, opened);
            async Task Download() { Row("driver").Actions[0].Command.Execute(null); await vm.Current; }
            var fetched = 0; pc.Rates.Fetch = () => { fetched++; throw new System.Net.WebException("x"); };
            answer = false; await Download(); Assert.Equal(0, fetched); // asks first
            answer = true; await Download(); Assert.Equal("UsbRate.Offline", vm.Message);
            pc.Rates.Fetch = () => new byte[] { 1, 2, 3 }; await Download(); Assert.Equal("UsbRate.BadZip", vm.Message);
            Assert.False(Row(pad.Instance).HasOptions); // no driver yet, nothing to choose
            zip = pc.Zip("evil"); Row("driver").Actions[1].Command.Execute(null); await vm.Current; Assert.Equal("UsbRate.BadZip", vm.Message);
            zip = Path.Combine(pc.Dir, "no.zip"); File.WriteAllText(zip, "x"); Row("driver").Actions[1].Command.Execute(null); await vm.Current; Assert.Equal("UsbRate.BadZip", vm.Message);
            zip = pc.Zip("NoPatch", "K1", "K4", "K8"); Row("driver").Actions[1].Command.Execute(null); await vm.Current; Assert.Equal("UsbRate.Imported", vm.Message);

            answer = false; await Pick("1000"); Assert.Empty(pc.Filters(pad)); Assert.Equal("0", Row(pad.Instance).Option.Id);
            Assert.False(File.Exists(Path.Combine(pc.Dir, "store", "incoming.zip")));
            answer = true; await Pick("1000"); Assert.Equal("UsbRate.Error.no-point", vm.Message); Assert.Empty(pc.Filters(pad));
            point = true; await Pick("1000"); Assert.Equal(1000, pc.Rates.CurrentHz(pad)); Assert.False(Row(pad.Instance).HasOptions); // on trial
            time.SetResult(0); await vm.Waiting; // nobody answered
            Assert.Empty(pc.Filters(pad)); Assert.Null(pc.Rates.Installed()); Assert.Equal("UsbRate.WentBack", vm.Message); Assert.DoesNotContain(vm.Rows, r => r.Id == "trial");

            time = new TaskCompletionSource<int>(); await Pick("1000"); Row("trial").Actions[0].Command.Execute(null); // kept
            time.SetResult(0); await vm.Waiting; Assert.Equal(1000, pc.Rates.CurrentHz(pad));
            time = new TaskCompletionSource<int>(); await Pick("8000"); Assert.Contains("UsbRate.Confirm.Patch", asked); Assert.Equal(8000, pc.Rates.CurrentHz(pad));
            time.SetResult(0); await vm.Waiting; Assert.Equal(1000, pc.Rates.CurrentHz(pad)); // back to what was kept, not to the factory rate
            pc.Integrity = true; vm.Actions[0].Command.Execute(null); await vm.Current;
            Assert.DoesNotContain(Row(pad.Instance).Options, o => o.Id == "8000"); Assert.Equal("UsbRate.Integrity", Row("driver").Warning);
            vm.Actions[2].Command.Execute(null); await vm.Current; Assert.Empty(pc.Filters(pad)); Assert.Null(pc.Rates.Installed()); pc.AllAlive();
        }
    }

    [Fact]
    public async Task Interrupts_NeedAYes_AndARestorePoint()
    {
        const string id = @"PCI\A\1", path = @"HKLM\SYSTEM\CurrentControlSet\Enum\" + id, msi = path + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
        reg.SetValue(path, "ClassGUID", "{4d36e96c-e325-11ce-bfc1-08002be10318}", RegistryValueKind.String); reg.SetValue(path, "DeviceDesc", "Sound", RegistryValueKind.String);
        ctx.InterruptUse = _ => new InterruptUse { Support = 3, Irqs = { 17 } };
        ctx.Cores = () => new[] { new CpuCore { Index = 0, First = 0 }, new CpuCore { Index = 1, First = 2 } };
        var point = false; var catalog = 0; ctx.CreateRestorePoint = (_, __) => point;
        var vm = new InterruptsViewModel(ctx, Loc(), new OperationRunner(), Ask, () => catalog++);
        await Show(vm);
        ToolRow Row() => vm.Rows.Single(r => r.Id == id);
        async Task On() { Row().Actions.Single(a => a.Label == "Interrupts.TurnOn").Command.Execute(null); await vm.Current; }
        answer = false; await On(); Assert.Null(reg.GetValue(msi, "MSISupported"));
        answer = true; await On(); Assert.Null(reg.GetValue(msi, "MSISupported")); Assert.Equal("Interrupts.NoPoint", vm.Message); Assert.Equal(0, catalog);
        point = true; await On(); Assert.Equal(1, reg.GetValue(msi, "MSISupported")); Assert.Equal("Interrupts.Waits", Row().Note); Assert.Equal(1, catalog);
        Row().Option = Row().Options.Single(o => o.Id == "2"); await vm.Current;
        Assert.Equal("2", Row().Option.Id);
        vm.Actions[1].Command.Execute(null); await vm.Current;
        Assert.Null(reg.GetValue(msi, "MSISupported")); Assert.Equal("", Row().Option.Id);
    }

    [Fact]
    public async Task Diagnostics_ExportHasNoPersonalData()
    {
        var file = Path.Combine(dir, "r.txt");
        var vm = new DiagnosticsViewModel(ctx, Loc(), new OperationRunner(), _ => file);
        await Show(vm); vm.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Contains(vm.Rows, r => r.State.StartsWith((1.4).ToString("0.000", CultureInfo.CurrentCulture)) && r.StateKind == ToolState.Good);
        vm.Actions[2].Command.Execute(null);
        var t = File.ReadAllText(file); Assert.Contains("SSD", t); Assert.DoesNotContain("Mic of " + Environment.UserName, t);
    }

    [Fact]
    public async Task Log_ReadsFiltersAndUndoes()
    {
        reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\Fax", "Start", 3, RegistryValueKind.DWord);
        ServiceSwitch.Set(ctx.Engine, reg, run, "Fax", "disabled"); reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\Fax", "Start", 4, RegistryValueKind.DWord);
        File.WriteAllLines(ctx.LogFile, new[] { "2026-01-01 10:00:00 | set | services-page | service:Fax | manual -> auto", "broken", "2026-01-01 11:00:00 | set | services-page | service:Fax | manual -> disabled", "2026-01-02 10:00:00 | error | x | boom" });
        var vm = new LogViewModel(ctx, Loc(), new OperationRunner(), Ask, _ => null, null);
        await Show(vm);
        Assert.Equal(3, vm.Rows.Count); Assert.Equal("x", vm.Rows[0].Title);
        Assert.Single(vm.Rows[1].Actions); Assert.Empty(vm.Rows[2].Actions); // one undo, on the newest
        vm.SetFilter.Execute("errors"); Assert.Single(vm.Rows); vm.SetFilter.Execute("all");
        vm.Rows[1].Actions[0].Command.Execute(null); await vm.Current;
        Assert.Equal("sc.exe config \"Fax\" start= demand", run.Ran.Last()); Assert.Empty(vm.Rows[1].Actions);
    }

    [Fact]
    public void News_ShowsOnceAfterAnUpdate_NeverOnANewInstall()
    {
        var m = Path.Combine(dir, "news.txt");
        NewsViewModel Make(string v, bool first = false) => new NewsViewModel(m, v, first, Loc(), _ => { }, null);
        Assert.False(Make("0.7.0", true).IsOpen); Assert.False(Make("0.7.0").IsOpen);
        var n = Make("0.8.0"); Assert.True(n.IsOpen); n.DontShowAgain = true; n.Close.Execute(null); Assert.False(n.IsOpen);
        Assert.False(Make("0.9.0").IsOpen);
    }

    [Fact]
    public void HotFor30_NeedsThirtyReadingsInARow()
    {
        LiveSample S(double? c) => new LiveSample { Sensors = new SensorSnapshot { CpuTempC = c } };
        bool Hot(IEnumerable<LiveSample> l) => HomeViewModel.HotFor30(l.ToList(), s => s.Sensors?.CpuTempC, 90);
        Assert.True(Hot(Enumerable.Repeat(S(91), 30))); Assert.False(Hot(Enumerable.Repeat(S(91), 29)));
        Assert.False(Hot(Enumerable.Repeat(S(91), 29).Concat(new[] { S(89) }))); Assert.False(Hot(Enumerable.Repeat(S(null), 30))); // no reading is not heat
    }
}
