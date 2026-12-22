using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class OverclockViewModelTests : IDisposable
{
    const string Url = "https://www.msi.com/Landing/afterburner/graphics-cards";
    const string PagingPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    const long Gb = 1073741824L;

    class FakeHardware : IHardwareSource { public HardwareInfo Info; public HardwareInfo Read() => Info; }
    class FakeEvents : IStabilityEvents { public bool Crash; public bool CrashSince(DateTime utc) => Crash; }
    readonly FakeEvents events = new FakeEvents();

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-ocvm-" + Guid.NewGuid().ToString("N"));
    readonly List<string> log = new List<string>();
    readonly FakeRegistry reg = new FakeRegistry();
    readonly FakeCommandRunner cmd = new FakeCommandRunner();
    readonly FakeHardware hardware = new FakeHardware();
    readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });
    readonly Localizer loc;
    readonly BackupStore backup;
    FakeMacmView view;
    FakeChange sysmain;
    OverclockContent content;
    bool battery, denied;
    string exe = @"C:\Afterburner\MSIAfterburner.exe";
    readonly List<string> urls = new List<string>(), started = new List<string>();
    int asked;

    static LocalizedText T(string es, string en) => new LocalizedText { Es = es, En = en };

    public OverclockViewModelTests()
    {
        Directory.CreateDirectory(dir);
        loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("en-US"));
        backup = new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json"));
        content = new OverclockContent();
        foreach (var k in new[] { "cpu-locked", "ram-laptop", "cpu-intel-asus", "ram-xmp-asus", "cpu-intel-generic", "ram-xmp-generic" })
            content.Guides[k] = T("es " + k, "guide " + k);
        content.UnlockedCpuPatterns.Add(@"[0-9]{4,5}K[FS]?");
        view = FakeMacmView.Valid();
        view.SetEntry(0, 0, 0); // flags 0: nothing controllable (an integrated GPU)
        Wire(view);
    }

    public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

    // Afterburner acts as soon as the flush command is written.
    static void Wire(FakeMacmView v) =>
        v.AfterWrite = (o, val) => { if (o == MacmLayout.OffCommand && val == MacmLayout.FlushCommand) v.SetHeader(MacmLayout.OffCommand, 0); };

    static HardwareInfo Athlon() => new HardwareInfo
    {
        IsLaptop = true, TotalRamBytes = 4 * Gb,
        Cpu = new CpuInfo { Name = "AMD Athlon Silver 3050U with Radeon Graphics", Manufacturer = "AuthenticAMD", Cores = 2, Threads = 2 },
        Board = new BoardInfo { Manufacturer = "LENOVO", Product = "X" },
        Ram = new List<RamModule> { new RamModule { CapacityBytes = 4 * Gb, SmbiosMemoryType = 26, FormFactor = 12, SpeedMts = 2400, ConfiguredMts = 2400 } },
        Gpus = new List<GpuInfo> { new GpuInfo { Name = "AMD Radeon Graphics", Vendor = "amd" } },
    };

    static HardwareInfo DesktopK() => new HardwareInfo
    {
        IsLaptop = false, TotalRamBytes = 16 * Gb,
        Cpu = new CpuInfo { Name = "Intel(R) Core(TM) i7-12700K", Manufacturer = "GenuineIntel", Cores = 12, Threads = 20 },
        Board = new BoardInfo { Manufacturer = "ASUSTeK COMPUTER INC.", Product = "ROG STRIX Z690-A" },
        Ram = new List<RamModule>
        {
            new RamModule { CapacityBytes = 8 * Gb, SmbiosMemoryType = 34, FormFactor = 8, SpeedMts = 4800, ConfiguredMts = 4800 },
            new RamModule { CapacityBytes = 8 * Gb, SmbiosMemoryType = 34, FormFactor = 8, SpeedMts = 4800, ConfiguredMts = 4800 },
        },
    };

    OverclockViewModel Vm(HardwareInfo hw, bool? confirmAnswer = true, OpTicX.Engine.SystemAccess.LiveReadings live = null, IDisplayModes displays = null)
    {
        hardware.Info = hw;
        var factory = new Func<TweakDefinition, IReadOnlyList<IChange>>(t => sysmain != null && t.Id == "sysmain-off" ? new IChange[] { sysmain } : new IChange[0]);
        var ctx = new CliContext
        {
            Catalog = new Catalog { Tweaks = new List<TweakDefinition> { new TweakDefinition { Id = "sysmain-off", Type = "toggle" } } },
            Engine = new TweakEngine(backup, factory, t => true, log.Add, () => false),
            Registry = reg, Commands = cmd, Log = log.Add,
            Hardware = hardware, OverclockContent = content, Displays = displays,
            Macm = new MacmClient(() => denied ? throw new UnauthorizedAccessException("access denied") : (IMacmView)view, log.Add, _ => { }),
        };
        ctx.GpuStepper = new GpuStepper(ctx.Macm, events, Path.Combine(dir, "overclock-state.yml"), log.Add, () => DateTime.UtcNow, d => Directory.CreateDirectory(d));
        loc.Resource = k => k == "Overclock.YourPc" ? "PC: {0}" : k == "Overclock.Cores" ? "{0} cores" : k == "Overclock.Ram.Module" ? "{0} module {1}"
            : k == "Overclock.RestoreFailed" || k == "Overclock.RevertNotApplied" || k == "Overclock.CrashNotReverted" ? k + " {0}" : k;
        return new OverclockViewModel(ctx, runner, loc, confirmAnswer == null ? (Func<string, bool>)null : m => { asked++; return confirmAnswer.Value; },
            () => battery, urls.Add, started.Add, null, () => exe, live);
    }

    [Fact]
    public void EmptyStandby_SaysDone_OrWhyNot()
    {
        var vm = Vm(Athlon()); var ran = 0;
        vm.StandbyCleaner = () => ran++; vm.EmptyStandby.Execute(null);
        Assert.Equal(1, ran); Assert.Equal("Overclock.Standby.Done", vm.Summary);
        vm.StandbyCleaner = () => throw new InvalidOperationException("denied"); vm.EmptyStandby.Execute(null);
        Assert.Equal("denied", vm.Summary);
    }

    [Fact]
    public void Overclock_ShownHidden_StartsAndStopsLive()
    {
        var live = new OpTicX.Engine.SystemAccess.LiveReadings(new FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream());
        var vm = Vm(Athlon(), live: live);
        vm.OnShown(); Assert.True(live.IsRunning);
        vm.OnHidden(); Assert.False(live.IsRunning);
        Assert.Equal("—", vm.LiveCpuText);
        Assert.Contains("AMD Athlon Silver 3050U", vm.CpuSpec);
    }

    [Fact]
    public void Overclock_NullLive_DoesNotThrow()
    {
        var vm = Vm(Athlon());
        vm.OnShown(); vm.OnHidden();
        Assert.Equal("—", vm.LiveGpuText);
    }

    class Bench : IGpuBench, IDisposable
    {
        public Func<int> Core; public int FailsAt = int.MaxValue; public bool Closed;
        public GpuRun Run(TimeSpan t, Func<bool> stop) { stop(); return Core() >= FailsAt ? new GpuRun { Error = true } : new GpuRun { Core = 100 + Core() / 10000.0, Memory = 100 }; }
        public void Reopen() { }
        public void Dispose() => Closed = true;
    }

    [Theory, InlineData(60, false, 30000, "GpuSearch.Better"), InlineData(99, false, 0, "GpuSearch.Stop.TooHot"), InlineData(60, true, 0, "Overclock.Step.Battery")]
    public async Task Search_keeps_what_holds_and_stops_on_heat_or_battery(double temp, bool unplugged, int core, string text)
    {
        view = FakeMacmView.Valid(); Wire(view);
        var vm = Vm(Athlon()); battery = unplugged;
        var bench = new Bench { Core = () => view.GetEntry(0, 47), FailsAt = 60000 };
        vm.OpenBench = id => { Assert.Equal("VEN_10DE&DEV_25A2", id); return bench; }; vm.GpuTemp = () => temp;
        vm.SearchStart.Execute(null); await vm.Search;
        Assert.Equal(text, vm.SearchText); Assert.Equal(core, view.GetEntry(0, 47)); Assert.True(vm.IsNotSearching);
        Assert.Equal(!unplugged, bench.Closed);
    }

    [Fact] public async Task Search_without_a_yes_touches_nothing()
    {
        view = FakeMacmView.Valid(); Wire(view);
        var vm = Vm(Athlon(), false); vm.OpenBench = id => throw new InvalidOperationException("opened");
        vm.SearchStart.Execute(null); await vm.Search;
        Assert.Equal(1, asked); Assert.Equal("GpuSearch.Intro", vm.SearchText); Assert.Equal(0, view.GetEntry(0, 47));
    }

    static GpuControlRowViewModel Row(OverclockViewModel vm, string id) => vm.GpuRows.First(r => r.Id == id);

    // Desktop-like GPU with core and memory boost, limits unavailable: the first step is a core clock one.
    void BoostOnly(bool power = false)
    {
        view.SetEntry(0, 0, 0x800 | 0x1000 | (power ? 0x400 | 0x2000 : 0));
    }

    [Fact]
    public void Athlon_shows_locked_cpu_no_bios_ram_guide_and_gpu_unavailable()
    {
        cmd.Results["powercfg.exe /getactivescheme"] = new OpTicX.Engine.SystemAccess.CommandResult { ExitCode = 0, Output = "Power Scheme GUID: " + PowerSchemeChange.OpticxGuid + "  (OpTicX)" };
        var vm = Vm(Athlon());
        Assert.Equal("", vm.LoadError);
        Assert.False(vm.IsAnalyzing);
        Assert.Contains("AMD Athlon Silver 3050U", vm.SummaryLine);
        Assert.Contains("4 GB DDR4", vm.SummaryLine);
        Assert.Contains("Overclock.Cpu.Locked", vm.CpuText);
        Assert.Equal("Overclock.Turbo.On", vm.TurboText);
        Assert.Equal("guide cpu-locked", vm.CpuGuide);
        Assert.Equal("guide ram-laptop", vm.RamGuide);
        Assert.Contains("4 GB DDR4-2400 (1 module SO-DIMM)", vm.RamText);
        Assert.Equal(GpuState.Ready, vm.GpuState);
        Assert.Equal(new[] { "CoreBoost", "MemoryBoost", "PowerLimit", "ThermalLimit" }, vm.GpuRows.Select(r => r.Id).ToArray());
        Assert.All(vm.GpuRows, r => Assert.False(r.IsAvailable));
        Assert.False(vm.StepUp.CanExecute(null));
    }

    [Fact]
    public void Plan_not_active_says_so()
    {
        cmd.Results["powercfg.exe /getactivescheme"] = new OpTicX.Engine.SystemAccess.CommandResult { ExitCode = 0, Output = "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)" };
        Assert.Equal("Overclock.Turbo.Off", Vm(Athlon()).TurboText);
    }

    [Fact]
    public void Desktop_k_cpu_shows_vendor_guide()
    {
        var vm = Vm(DesktopK());
        Assert.Contains("Overclock.Cpu.Unlocked", vm.CpuText);
        Assert.Equal("guide cpu-intel-asus", vm.CpuGuide);
        Assert.Equal("guide ram-xmp-asus", vm.RamGuide);
    }

    [Fact]
    public void Unknown_board_falls_back_to_generic_guide()
    {
        var hw = DesktopK(); hw.Board = new BoardInfo { Manufacturer = "Acme", Product = "Z" };
        var vm = Vm(hw);
        Assert.Equal("guide cpu-intel-generic", vm.CpuGuide);
        Assert.Equal("guide ram-xmp-generic", vm.RamGuide);
    }

    [Fact]
    public void StepUp_asks_once_and_does_nothing_on_no()
    {
        BoostOnly();
        var vm = Vm(DesktopK(), confirmAnswer: false);
        Assert.True(vm.StepUp.CanExecute(null));
        vm.StepUp.Execute(null);
        Assert.Equal(1, asked);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Empty(vm.Summary);

        var yes = Vm(DesktopK(), confirmAnswer: true);
        asked = 0;
        yes.StepUp.Execute(null);
        Assert.Equal(1, asked);
        Assert.Equal(15000, view.GetEntry(0, 47));
        Assert.Equal("Overclock.Result.Applied", yes.Summary);
        Assert.Contains("Overclock.Step.Testing", yes.StepText);
        Assert.False(yes.StepUp.CanExecute(null));
        Assert.True(yes.MarkStable.CanExecute(null));

        yes.MarkStable.Execute(null);
        Assert.Equal("Overclock.StepStable", yes.Summary);
        yes.StepUp.Execute(null); // second step of the same GPU: no new question
        Assert.Equal(1, asked);
        Assert.Equal(30000, view.GetEntry(0, 47));
    }

    [Fact]
    public void StepUp_without_confirm_callback_does_nothing()
    {
        BoostOnly();
        var vm = Vm(DesktopK(), confirmAnswer: null);
        vm.StepUp.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
    }

    [Fact]
    public void StepUp_disabled_on_battery()
    {
        BoostOnly();
        battery = true;
        var vm = Vm(Athlon());
        Assert.Equal(GpuState.Ready, vm.GpuState);
        Assert.False(vm.StepUp.CanExecute(null));
        Assert.Equal("Overclock.Step.Battery", vm.StepText);
        vm.StepUp.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal(0, asked);
    }

    [Fact]
    public void Unplugging_during_a_test_interrupts_the_step_on_refresh()
    {
        BoostOnly();
        var vm = Vm(Athlon());
        vm.StepUp.Execute(null);
        Assert.Equal(15000, view.GetEntry(0, 47)); // laptop: same core step as a desktop
        battery = true;
        vm.Refresh.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal("Overclock.StepInterrupted", vm.Summary);
        Assert.False(vm.MarkStable.CanExecute(null));
    }

    [Fact]
    public void Failed_revert_is_reported_and_the_step_stays_in_test()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        view.AfterWrite = null; // Afterburner stops answering
        vm.MarkFailed.Execute(null);
        Assert.Contains("Overclock.RevertNotApplied", vm.Summary);
        Assert.True(vm.MarkFailed.CanExecute(null));
        Assert.Contains("Overclock.Step.Testing", vm.StepText);
    }

    [Fact]
    public void Only_boost_controls_are_listed_available_with_values()
    {
        BoostOnly();
        view.SetEntry(0, 47, 15000);
        var vm = Vm(Athlon());
        Assert.True(Row(vm, "CoreBoost").IsAvailable);
        Assert.Equal("+15 MHz", Row(vm, "CoreBoost").Value);
        Assert.Equal("0 MHz", Row(vm, "CoreBoost").Factory);
        Assert.Equal("+300 MHz", Row(vm, "CoreBoost").Max);
        Assert.False(Row(vm, "PowerLimit").IsAvailable);
        // One row per clock: the plain clock is never listed next to its boost (offset) row.
        Assert.Equal(new[] { "CoreBoost", "MemoryBoost", "PowerLimit", "ThermalLimit" }, vm.GpuRows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Plain_clock_gpu_lists_the_plain_rows_without_boost_rows()
    {
        view = FakeMacmView.PlainClocks();
        Wire(view);
        var vm = Vm(DesktopK());
        Assert.Equal(new[] { "CoreClock", "MemoryClock", "PowerLimit", "ThermalLimit" }, vm.GpuRows.Select(r => r.Id).ToArray());
        Assert.True(Row(vm, "CoreClock").IsAvailable);
    }

    string Paging() => string.Join("|", (string[])reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")]);

    // Paging was off before the fix: Undo would turn it off again, so it asks first.
    [Fact]
    public void Undo_back_to_paging_off_asks_first_and_no_changes_nothing()
    {
        reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")] = new[] { "" };
        var vm = Vm(Athlon(), confirmAnswer: false);
        Assert.Equal(new[] { "Overclock.Mem.PagingDisabled" }, vm.MemoryChecks);
        vm.ApplyMemoryFixes.Execute(null);
        Assert.Equal(0, asked); // putting back the Windows default needs no question
        Assert.Equal(@"?:\pagefile.sys", Paging());

        vm.UndoMemoryFixes.Execute(null);
        Assert.Equal(1, asked);
        Assert.Equal(@"?:\pagefile.sys", Paging());

        Vm(Athlon(), confirmAnswer: null).UndoMemoryFixes.Execute(null);
        Assert.Equal(@"?:\pagefile.sys", Paging());

        var yes = Vm(Athlon(), confirmAnswer: true);
        yes.UndoMemoryFixes.Execute(null);
        Assert.Equal(2, asked);
        Assert.Equal("", Paging());
        Assert.Equal("Overclock.Mem.Undone", yes.Summary);
    }

    [Fact]
    public void Stable_after_a_crash_records_failed_and_reverts()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        events.Crash = true; // driver reset during the test, no refresh since
        vm.MarkStable.Execute(null);
        Assert.Equal("Overclock.CrashReverted", vm.Summary);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal(StepStatus.Failed, Status());
    }

    [Fact]
    public void Step_on_a_gpu_that_left_afterburner_changes_nothing()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        view.SetAnsi(0, 3500, "VEN_10DE&DEV_9999"); // another card at that index now
        vm.StepUp.Execute(null);
        Assert.Equal("Overclock.Result.GpuChanged", vm.Summary);
        Assert.Equal(0, view.GetEntry(0, 47));
    }

    [Fact]
    public void Test_reset_by_a_restart_ends_without_writing()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        view.SetEntry(0, 47, 0); // Afterburner back at factory after a normal restart
        var writes = 0;
        view.AfterWrite = (o, v) => writes++;
        vm.Refresh.Execute(null);
        Assert.Equal("Overclock.StepResetByRestart", vm.Summary);
        Assert.Equal(0, writes);
        Assert.Equal(StepStatus.Interrupted, Status());
        Assert.False(vm.MarkStable.CanExecute(null));
    }

    [Fact]
    public void Crash_with_failed_revert_on_battery_keeps_the_crash_message()
    {
        BoostOnly();
        var vm = Vm(Athlon());
        vm.StepUp.Execute(null);
        battery = true;
        events.Crash = true;
        view.AfterWrite = null; // Afterburner stops answering
        vm.Refresh.Execute(null);
        Assert.StartsWith("Overclock.CrashNotReverted", vm.Summary);
        Assert.DoesNotContain("Overclock.RevertNotApplied", vm.Summary);
        Assert.Equal(StepStatus.Testing, Status());
    }

    [Fact]
    public void Afterburner_access_error_keeps_the_rest_of_the_page()
    {
        denied = true;
        var vm = Vm(DesktopK());
        Assert.Equal("", vm.LoadError);
        Assert.Equal(GpuState.Incompatible, vm.GpuState);
        Assert.Contains("Overclock.Cpu.Unlocked", vm.CpuText);
        Assert.NotEmpty(vm.RamText);
    }

    [Fact]
    public void Desktop_on_battery_cannot_step_and_a_test_is_interrupted()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        battery = true; // a desktop on a UPS battery reports AC offline too
        vm.Refresh.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal("Overclock.StepInterrupted", vm.Summary);
        Assert.False(vm.StepUp.CanExecute(null));
        Assert.Equal("Overclock.Step.Battery", vm.StepText);
    }

    [Fact]
    public void No_cpu_patterns_show_unknown_not_locked()
    {
        content.UnlockedCpuPatterns.Clear();
        var vm = Vm(DesktopK());
        Assert.Contains("Overclock.Cpu.Unknown", vm.CpuText);
        Assert.Equal("", vm.CpuGuide);
    }

    [Fact]
    public void Restore_with_nothing_to_write_back_has_its_own_reason()
    {
        BoostOnly(power: true);
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);    // limits step: originals saved for every control
        vm.MarkStable.Execute(null);
        view.SetEntry(0, 0, 0x400); // Afterburner now offers only the power limit
        vm.Refresh.Execute(null);
        vm.RestoreMine.Execute(null);
        Assert.Equal("Overclock.RestoreFailed Overclock.Result.NothingToRestore", vm.Summary);
    }

    [Fact]
    public void Restore_buttons_put_values_back()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        Assert.Equal(15000, view.GetEntry(0, 47));
        Assert.True(vm.RestoreMine.CanExecute(null));
        vm.RestoreMine.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal("Overclock.Restored", vm.Summary);
        vm.RestoreFactory.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
    }

    [Fact]
    public void Memory_fix_saves_original_and_undo_restores()
    {
        const string original = @"C:\pagefile.sys 512 1024";
        reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")] = new[] { original };
        cmd.Results["powershell.exe -NoProfile -NonInteractive -Command \"(Get-MMAgent).MemoryCompression\""] = new OpTicX.Engine.SystemAccess.CommandResult { ExitCode = 0, Output = "False" };
        var vm = Vm(Athlon());
        Assert.Equal(new[] { "Overclock.Mem.PagingFixedSmall", "Overclock.Mem.CompressionOff" }, vm.MemoryChecks);
        Assert.True(vm.ApplyMemoryFixes.CanExecute(null));
        Assert.False(vm.UndoMemoryFixes.CanExecute(null));

        vm.ApplyMemoryFixes.Execute(null);
        Assert.Equal(@"?:\pagefile.sys", string.Join("|", (string[])reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")]));
        Assert.Contains(cmd.Calls, c => c.Value.Contains("Enable-MMAgent -MemoryCompression"));
        Assert.Equal("Overclock.Mem.Applied", vm.Summary);
        Assert.True(vm.UndoMemoryFixes.CanExecute(null));
        Assert.Contains(backup.Keys(Scope.Machine, "registry:" + PagingPath), k => k.Contains("PagingFiles"));

        vm.UndoMemoryFixes.Execute(null);
        Assert.Equal(original, string.Join("|", (string[])reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")]));
        Assert.Empty(backup.Keys(Scope.Machine, "MMAgent")); // the fake keeps answering "False", so nothing needed writing back
        Assert.Equal("Overclock.Mem.Undone", vm.Summary);
        Assert.False(vm.UndoMemoryFixes.CanExecute(null));
    }

    [Fact]
    public void Memory_checks_are_empty_with_plenty_of_ram()
    {
        reg.Values[FakeRegistry.K(PagingPath, "PagingFiles")] = new[] { @"C:\pagefile.sys 512 1024" };
        Assert.Empty(Vm(DesktopK()).MemoryChecks);
    }

    [Fact]
    public void SysMain_off_with_4gb_shows_warning()
    {
        sysmain = new FakeChange("service:SysMain", "disabled", "disabled", "auto");
        var vm = Vm(Athlon());
        Assert.Contains("Overclock.SysMainLowRam", vm.RamIssues);

        sysmain.Value = "auto";
        vm.Refresh.Execute(null);
        Assert.DoesNotContain("Overclock.SysMainLowRam", vm.RamIssues);
    }

    [Fact]
    public void SysMain_off_with_16gb_shows_no_warning()
    {
        sysmain = new FakeChange("service:SysMain", "disabled", "disabled", "auto");
        Assert.DoesNotContain("Overclock.SysMainLowRam", Vm(DesktopK()).RamIssues);
    }

    [Fact]
    public void Afterburner_not_installed_opens_official_page()
    {
        view = null; exe = null; // no shared memory, no install
        var vm = Vm(Athlon());
        Assert.Equal(GpuState.NotInstalled, vm.GpuState);
        Assert.False(vm.StartAfterburner.CanExecute(null));
        vm.OpenAfterburnerPage.Execute(null);
        Assert.Equal(new[] { Url }, urls);
    }

    [Fact]
    public void Afterburner_installed_but_closed_offers_to_start_it()
    {
        view = null;
        var vm = Vm(Athlon());
        Assert.Equal(GpuState.NotRunning, vm.GpuState);
        Assert.True(vm.StartAfterburner.CanExecute(null));
        vm.StartAfterburner.Execute(null);
        Assert.Equal(new[] { exe }, started);
        Assert.Empty(vm.GpuRows);
    }

    [Fact]
    public void Incompatible_afterburner_is_read_only()
    {
        view = FakeMacmView.Valid(version: 0x00030000);
        var vm = Vm(Athlon());
        Assert.Equal(GpuState.Incompatible, vm.GpuState);
        Assert.False(vm.StepUp.CanExecute(null));
    }

    [Fact]
    public void Reader_failure_goes_to_LoadError_and_ends_analyzing()
    {
        var vm = Vm(null); // Read() returns null
        Assert.NotEqual("", vm.LoadError);
        Assert.False(vm.IsAnalyzing);
    }

    [Fact]
    public void Second_gpu_is_selectable_and_commands_follow_it()
    {
        view = FakeMacmView.Valid(entries: 2);
        view.SetEntry(0, 0, 0); // GPU 0 exposes nothing
        view.SetEntry(0, 0, 0);
        view.SetEntry(1, 0, 0x800 | 0x1000);
        view.SetAnsi(1, 3500, "VEN_10DE&DEV_2582");
        Wire(view);
        var vm = Vm(DesktopK());
        Assert.Equal("VEN_10DE&DEV_2582", vm.SelectedGpu.GpuId); // first GPU with a control
        vm.StepUp.Execute(null);
        Assert.Equal(15000, view.GetEntry(1, 47));
        Assert.Equal(0, view.GetEntry(0, 47));
    }

    [Fact]
    public void Stable_on_a_laptop_that_is_now_on_battery_interrupts_the_step()
    {
        BoostOnly();
        var vm = Vm(Athlon());
        vm.StepUp.Execute(null);
        battery = true; // unplugged during the test, no refresh in between
        vm.MarkStable.Execute(null);
        Assert.Equal("Overclock.StepInterrupted", vm.Summary);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal(StepStatus.Interrupted, Status());
    }

    StepStatus Status() => new GpuStepper(new MacmClient(() => view, null, _ => { }), events, Path.Combine(dir, "overclock-state.yml"), null, () => DateTime.UtcNow, d => Directory.CreateDirectory(d))
        .State("VEN_10DE&DEV_25A2").Steps.Last().Status;

    [Fact]
    public void Stable_on_battery_with_failed_revert_keeps_the_step_testing()
    {
        BoostOnly();
        var vm = Vm(Athlon());
        vm.StepUp.Execute(null);
        battery = true;
        view.AfterWrite = null;
        vm.MarkStable.Execute(null);
        Assert.Contains("Overclock.RevertNotApplied", vm.Summary);
        Assert.Equal(StepStatus.Testing, Status());
    }

    [Fact]
    public void Crash_found_on_refresh_is_reported_and_rolled_back()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        events.Crash = true;
        vm.Refresh.Execute(null);
        Assert.Equal("Overclock.CrashReverted", vm.Summary);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.False(vm.MarkStable.CanExecute(null));
    }

    [Fact]
    public void Crash_with_failed_revert_blocks_stable_but_allows_failed()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        events.Crash = true;
        view.AfterWrite = null;
        vm.Refresh.Execute(null);
        Assert.Contains("Overclock.CrashNotReverted", vm.Summary);
        Assert.False(vm.MarkStable.CanExecute(null));
        Assert.True(vm.MarkFailed.CanExecute(null));
        Assert.Equal(StepStatus.Testing, Status());
        view.SetHeader(MacmLayout.OffCommand, 0); Wire(view); // Afterburner took the pending flush and answers again: retry
        vm.MarkFailed.Execute(null);
        Assert.Equal(StepStatus.Failed, Status());
    }

    [Fact]
    public void Restore_buttons_are_disabled_when_the_gpu_has_no_control()
    {
        var vm = Vm(Athlon()); // flags 0
        Assert.Equal(GpuState.Ready, vm.GpuState);
        Assert.False(vm.RestoreFactory.CanExecute(null));
        Assert.False(vm.RestoreMine.CanExecute(null));
    }

    [Fact]
    public void Restore_failure_has_its_own_message()
    {
        BoostOnly();
        var vm = Vm(DesktopK());
        vm.StepUp.Execute(null);
        view.AfterWrite = null;
        vm.RestoreFactory.Execute(null);
        Assert.Contains("Overclock.RestoreFailed", vm.Summary);
    }

    string StartupExe(bool on)
    {
        var d = Path.Combine(dir, "ab"); Directory.CreateDirectory(Path.Combine(d, "Profiles"));
        File.WriteAllText(Path.Combine(d, "Profiles", "VEN_10DE&DEV_25A2.cfg"), on ? "[Startup]\nFormat=2\nProfile1=1\n" : "[Startup]\n");
        return Path.Combine(d, "MSIAfterburner.exe");
    }

    [Fact]
    public void Startup_on_disables_stepup_and_warns()
    {
        BoostOnly();
        exe = StartupExe(true);
        var vm = Vm(DesktopK());
        Assert.Equal("Overclock.Startup.On", vm.StartupWarning);
        Assert.False(vm.StepUp.CanExecute(null));
    }

    [Fact]
    public void Startup_turned_on_after_the_read_stops_the_step()
    {
        BoostOnly();
        exe = StartupExe(false);
        var vm = Vm(DesktopK());
        Assert.True(vm.StepUp.CanExecute(null));
        StartupExe(true); // user enabled it in Afterburner meanwhile
        vm.StepUp.Execute(null);
        Assert.Equal(0, view.GetEntry(0, 47));
        Assert.Equal("Overclock.Startup.On", vm.Summary);
        Assert.Equal("Overclock.Startup.On", vm.StartupWarning);
    }

    [Fact]
    public void Selected_gpu_survives_a_refresh()
    {
        view = FakeMacmView.Valid(entries: 2);
        view.SetEntry(0, 0, 0x800 | 0x1000);
        view.SetEntry(1, 0, 0x800 | 0x1000);
        view.SetAnsi(1, 3500, "VEN_10DE&DEV_2582");
        Wire(view);
        var vm = Vm(DesktopK());
        vm.SelectedGpu = vm.Gpus[1];
        vm.Refresh.Execute(null);
        Assert.Equal("VEN_10DE&DEV_2582", vm.SelectedGpu.GpuId);
        vm.StepUp.Execute(null);
        Assert.Equal("VEN_10DE&DEV_2582", vm.SelectedGpu.GpuId);
        Assert.Equal(15000, view.GetEntry(1, 47));
    }

    [Fact]
    public void Unavailable_text_is_only_set_for_unavailable_controls()
    {
        BoostOnly();
        var vm = Vm(Athlon());
        Assert.Equal("", Row(vm, "CoreBoost").UnavailableText);
        Assert.Equal("Overclock.Unavailable", Row(vm, "PowerLimit").UnavailableText);
    }

    [Fact]
    public void Gpu_options_use_the_friendly_names_of_the_scan()
    {
        view = FakeMacmView.Valid(entries: 2);
        view.SetEntry(0, 0, 0x800 | 0x1000);
        view.SetAnsi(0, 3500, "VEN_10DE&DEV_25A2");
        view.SetEntry(1, 0, 0);
        view.SetAnsi(1, 3500, "VEN_8086&DEV_46A3");
        Wire(view);
        var hw = DesktopK();
        hw.Gpus = new List<GpuInfo>
        {
            new GpuInfo { Name = "Intel(R) Iris(R) Xe Graphics", Vendor = "intel" },
            new GpuInfo { Name = "NVIDIA GeForce RTX 3050 Laptop GPU", Vendor = "nvidia" },
        };
        var vm = Vm(hw);
        Assert.Equal(new[] { "NVIDIA GeForce RTX 3050 Laptop GPU", "Intel(R) Iris(R) Xe Graphics" }, vm.GpuOptions.Select(o => o.Label).ToArray());
        Assert.Equal("NVIDIA GeForce RTX 3050 Laptop GPU", vm.GpuTitle);
        vm.SelectedGpuOption = vm.GpuOptions[1];
        Assert.Equal("Intel(R) Iris(R) Xe Graphics", vm.GpuTitle);
    }

    [Fact]
    public void Gpu_label_falls_back_to_the_index_and_vendor()
    {
        view = FakeMacmView.Valid(entries: 2);
        view.SetEntry(0, 0, 0x800 | 0x1000);
        view.SetAnsi(0, 3500, "VEN_1234&DEV_0001");
        view.SetEntry(1, 0, 0);
        view.SetAnsi(1, 3500, "VEN_10DE&DEV_25A2");
        Wire(view);
        var vm = Vm(DesktopK()); // the scan lists no GPU
        Assert.Equal("GPU 0", vm.GpuOptions[0].Label);
        Assert.Equal("GPU 1 · NVIDIA", vm.GpuOptions[1].Label);
    }

    class FakeDisplays : IDisplayModes
    {
        public List<DisplayInfo> Items = new List<DisplayInfo>();
        public List<string> Sets = new List<string>();
        public IReadOnlyList<DisplayInfo> List() => Items;
        public string SetHz(string device, int hz, bool save) { Sets.Add(device + "@" + hz + (save ? "!" : "")); Items.Single(d => d.Device == device).Hz = hz; return null; }
    }

    static FakeDisplays TwoDisplays() => new FakeDisplays { Items = new List<DisplayInfo>
    {
        new DisplayInfo { Device = "D1", Name = "Gaming", Width = 1920, Height = 1080, Hz = 60, MaxHz = 144 },
        new DisplayInfo { Device = "D2", Name = "Office", Width = 1920, Height = 1080, Hz = 60, MaxHz = 60 },
    } };

    [Fact]
    public void Displays_ShowCurrentAndMax_OnlyRaisableHaveTheButton()
    {
        var vm = Vm(Athlon(), displays: TwoDisplays());
        Assert.Equal(2, vm.DisplayRows.Count);
        Assert.StartsWith("Gaming: 1920×1080 · 60 Hz · Overclock.Display.Max", vm.DisplayRows[0].Text);
        Assert.True(vm.DisplayRows[0].CanRaise);
        Assert.False(vm.DisplayRows[1].CanRaise);
        Assert.Contains("Overclock.Display.AtMax", vm.DisplayRows[1].Text);
    }

    [Fact]
    public void Displays_ClosingDuringTheTest_GoesBack_Once()
    {
        var d = TwoDisplays();
        var vm = Vm(Athlon(), displays: d);
        var wait = new System.Threading.Tasks.TaskCompletionSource<bool>();
        vm.KeepWindow = () => wait.Task;
        vm.EndDisplayTest(); Assert.Empty(d.Sets); // nothing waiting
        vm.DisplayRows[0].UseMax.Execute(null);
        vm.EndDisplayTest(); vm.EndDisplayTest();
        wait.SetResult(true);
        Assert.Equal(new[] { "D1@144", "D1@60" }, d.Sets);
    }

    [Fact]
    public void Displays_UseMax_GoesBackByItself_UnlessKept()
    {
        var d = TwoDisplays();
        var vm = Vm(Athlon(), displays: d);
        var wait = new System.Threading.Tasks.TaskCompletionSource<bool>();
        vm.KeepWindow = () => wait.Task;
        vm.DisplayRows[0].UseMax.Execute(null);
        Assert.Equal(new[] { "D1@144" }, d.Sets);
        Assert.True(vm.ShowDisplayKeep);
        wait.SetResult(true); // nobody pressed «Mantener»
        Assert.Equal(new[] { "D1@144", "D1@60" }, d.Sets);
        Assert.False(vm.ShowDisplayKeep);

        var wait2 = new System.Threading.Tasks.TaskCompletionSource<bool>();
        vm.KeepWindow = () => wait2.Task;
        vm.DisplayRows[0].UseMax.Execute(null);
        vm.KeepDisplay.Execute(null);
        wait2.SetResult(true);
        Assert.Equal(new[] { "D1@144", "D1@60", "D1@144", "D1@144!" }, d.Sets); // saved only when kept
        Assert.False(vm.DisplayRows[0].CanRaise); // re-read: now at the maximum
    }
}
