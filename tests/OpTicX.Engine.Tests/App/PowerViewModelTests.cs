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
using OpTicX.Engine.Power;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class PowerViewModelTests : IDisposable
{
    const string SubUsb = "2a737441-1930-4402-8d77-b2bebba308a3", SubCpu = "54533251-82be-4824-96c1-47b60b740d00";
    const string SetUsb = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", SetBoost = "be337238-0d82-4146-a960-4f3749d470c7", SetMin = "893dee8e-2bef-41e0-89c6-b55d0929964c";

    class FakeReader : IPowerSettingsReader
    {
        public List<PowerSettingInfo> Items = new List<PowerSettingInfo>();
        public IReadOnlyList<string> Errors = new string[0];
        public int Reads;
        public IReadOnlyList<PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors) { Reads++; errors = Errors; return Items; }
    }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-pvm-" + Guid.NewGuid().ToString("N"));
    readonly List<string> log = new List<string>();
    readonly FakeReader reader = new FakeReader();
    readonly FakeCommandRunner cmd = new FakeCommandRunner();
    readonly FakeRegistry reg = new FakeRegistry();
    readonly BackupStore backup;
    readonly Localizer loc;
    readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });
    readonly string notesFile;

    public PowerViewModelTests()
    {
        Directory.CreateDirectory(dir);
        backup = new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json"));
        loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("en-US"));
        notesFile = Path.Combine(dir, "notes.yaml");
        File.WriteAllText(notesFile, SetUsb + ":\n  text:\n    es: nota es\n    en: note en\n  recommended:\n    es: Deshabilitado\n    en: Disabled\n  risk: low\n  apply: { ac: 0 }\n");
        reader.Items.Add(new PowerSettingInfo
        {
            SubgroupGuid = SubUsb, SubgroupName = "USB", SettingGuid = SetUsb, Name = "USB selective suspend", Description = "Turns off idle ports",
            Ac = 1, Dc = 1, AcDefault = 1, DcDefault = 1,
            Options = new[] { new PowerOption { Value = 0, Name = "Disabled" }, new PowerOption { Value = 1, Name = "Enabled" } },
        });
        reader.Items.Add(new PowerSettingInfo
        {
            SubgroupGuid = SubCpu, SubgroupName = "Processor", SettingGuid = SetBoost, Name = "Boost mode", Description = "Turbo policy",
            Ac = 2, Dc = 2, AcDefault = 2, DcDefault = null, Hidden = true,
            Options = new[] { new PowerOption { Value = 2, Name = "Aggressive" } },
        });
        reader.Items.Add(new PowerSettingInfo
        {
            SubgroupGuid = SubCpu, SubgroupName = "Processor", SettingGuid = SetMin, Name = "Minimum cores", Description = "Core parking",
            Ac = 50, Dc = 50, AcDefault = 10, DcDefault = 10, Min = 0, Max = 100, Increment = 1, Units = "%",
        });
        reg.Values[FakeRegistry.K(PowerAttributeChange.Root + SubCpu + "\\" + SetBoost, "Attributes")] = 1;
    }

    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    class FakeHardware : OpTicX.Engine.Overclock.IHardwareSource
    {
        public OpTicX.Engine.Overclock.HardwareInfo Info;
        public OpTicX.Engine.Overclock.HardwareInfo Read() => Info;
    }

    PowerViewModel Vm(OperationRunner r = null, OpTicX.Engine.Overclock.IHardwareSource hw = null, OpTicX.Engine.Analysis.ThermalState? cpu = null, bool laptop = false)
    {
        var ctx = new CliContext
        {
            Engine = new TweakEngine(backup, t => new IChange[0], t => true, log.Add, () => false),
            Registry = reg, Commands = cmd, Log = log.Add, Hardware = hw, BrakeFile = Path.Combine(dir, "brake.txt"),
        };
        if (laptop) ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(26100, true, new List<string>());
        if (cpu.HasValue) ctx.UseAnalysis(new OpTicX.Engine.Analysis.PcAnalysis { Cpu = cpu.Value });
        return new PowerViewModel(reader, PowerNotes.Load(notesFile), ctx, r ?? runner, loc);
    }

    static List<PowerSettingRowViewModel> Visible(PowerViewModel v) => v.Rows.Cast<PowerSettingRowViewModel>().ToList();
    static PowerSettingRowViewModel Find(PowerViewModel v, string set) => Visible(v).First(r => r.Info.SettingGuid == set);

    [Fact]
    public void Rows_GroupedBySubgroup()
    {
        var groups = Vm().Rows.Groups.Cast<System.Windows.Data.CollectionViewGroup>().ToDictionary(g => (string)g.Name, g => g.ItemCount);
        Assert.Equal(1, groups["USB"]);
        Assert.Equal(2, groups["Processor"]);
    }

    [Fact]
    public void Groups_CoverEverySettingExactlyOnce()
    {
        reader.Items.Add(new PowerSettingInfo { SubgroupGuid = "238c9fa8-0aad-41ed-83f4-97be242c8f20", SettingGuid = "11111111-0000-0000-0000-000000000001", Name = "Sleep after", Ac = 0, Dc = 0, Min = 0, Max = 10 });
        var v = Vm();
        Assert.Equal(Visible(v).Count, v.Groups.Sum(g => g.Rows.Count));
        Assert.Equal("Power.Group.processor", v.Groups.Single(g => g.Rows.Any(r => r.Info.SettingGuid == SetBoost)).TitleKey);
        Assert.Equal("Power.Group.sleep", v.Groups.Single(g => g.Rows.Any(r => r.Name == "Sleep after")).TitleKey);
        Assert.Equal("Power.Group.other", v.Groups.Single(g => g.Rows.Any(r => r.Info.SettingGuid == SetUsb)).TitleKey); // unknown subgroup, not dropped
    }

    [Fact]
    public void Search_FiltersByNameOrDescription()
    {
        var v = Vm();
        v.Search = "BOOST";
        Assert.Equal(new[] { SetBoost }, Visible(v).Select(r => r.Info.SettingGuid));
        v.Search = "parking";
        Assert.Equal(new[] { SetMin }, Visible(v).Select(r => r.Info.SettingGuid));
    }

    [Fact]
    public void OnlyOpTicX_ShowsNotedOnly()
    {
        var v = Vm();
        v.OnlyOpTicX = true;
        Assert.Equal(new[] { SetUsb }, Visible(v).Select(r => r.Info.SettingGuid));
    }

    [Fact]
    public void HideHidden_FiltersHidden()
    {
        var v = Vm();
        Assert.Equal(3, Visible(v).Count);
        v.ShowHidden = false;
        Assert.DoesNotContain(Visible(v), r => r.Info.SettingGuid == SetBoost);
    }

    [Fact]
    public void ChangeAc_CallsPowercfgSetAcValueIndex_AndSavesOriginal()
    {
        var v = Vm();
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000000 0x00000001 0x00000001" };
        Find(v, SetMin).Ac = 100;
        Assert.Contains(cmd.Calls, c => c.Key == "powercfg.exe" && c.Value == "/setacvalueindex SCHEME_CURRENT " + SubCpu + " " + SetMin + " 100");
        Assert.True(backup.TryGet(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":ac", out var saved));
        Assert.Equal("1", saved);
    }

    [Fact]
    public void ResetAc_WritesDefault_RemovesBackup()
    {
        var v = Vm();
        backup.SaveIfAbsent(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":ac", "7");
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000001 0x00000001" };
        Find(v, SetMin).ResetAc.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex SCHEME_CURRENT " + SubCpu + " " + SetMin + " 10");
        Assert.False(backup.TryGet(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":ac", out _));
    }

    [Fact]
    public void ResetDc_UnknownDefault_DisabledAndNoWrite()
    {
        var v = Vm();
        var row = Find(v, SetBoost);
        Assert.False(row.ResetDc.CanExecute(null));
        row.ResetDc.Execute(null);
        Assert.Empty(cmd.Calls);
        Assert.Contains("unknown", row.DcDefaultText);
        Assert.True(row.ResetAc.CanExecute(null));
    }

    [Fact]
    public void ToggleHidden_ClearsBit_AndSavesOriginal()
    {
        var v = Vm();
        Find(v, SetBoost).ToggleHidden.Execute(null);
        var path = PowerAttributeChange.Root + SubCpu + "\\" + SetBoost;
        Assert.Equal(0, (int)reg.Values[FakeRegistry.K(path, "Attributes")] & 1);
        Assert.True(backup.TryGet(Scope.Machine, "power-attr:" + SubCpu + ":" + SetBoost, out var saved));
        Assert.Equal("1", saved);
    }

    [Fact]
    public void RestoreAll_RevertsEverySavedPowerKey()
    {
        var v = Vm();
        backup.SaveIfAbsent(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", "33");
        backup.SaveIfAbsent(Scope.Machine, "power-attr:" + SubCpu + ":" + SetBoost, "1");
        backup.SaveIfAbsent(Scope.Machine, "power-setting:garbage;calc:x:ac", "1");
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000001 0x00000001" };
        v.RestoreAll.Execute(null);
        v.ConfirmRestore.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setdcvalueindex SCHEME_CURRENT " + SubCpu + " " + SetMin + " 33");
        Assert.DoesNotContain(cmd.Calls, c => c.Value.Contains("garbage"));
        Assert.False(backup.TryGet(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", out _));
        Assert.False(backup.TryGet(Scope.Machine, "power-attr:" + SubCpu + ":" + SetBoost, out _));
    }

    [Fact]
    public void ChangeFails_RowError_OthersUnaffected()
    {
        var v = Vm();
        cmd.Default = new CommandResult { ExitCode = 1, Output = "denied" };
        var bad = Find(v, SetMin);
        bad.Ac = 100;
        Assert.True(bad.HasError);
        Assert.False(Find(v, SetUsb).HasError);
        Assert.Equal(50u, bad.Ac); // snaps back to the real value
    }

    [Fact]
    public void ReaderErrors_ShownAndRowsStillListed()
    {
        reader.Errors = new[] { "setting x: boom" };
        var v = Vm();
        Assert.Equal(new[] { "setting x: boom" }, v.Errors);
        Assert.Equal(3, Visible(v).Count);
    }

    [Fact]
    public void NoteText_FollowsLanguage()
    {
        var v = Vm();
        var row = Find(v, SetUsb);
        Assert.Equal("note en", row.NoteText);
        Assert.True(row.HasNote);
        Assert.Equal("low", row.Risk);
        loc.Language = "es";
        Assert.Equal("nota es", row.NoteText);
        Assert.Equal("Recomendado: Deshabilitado", row.RecommendedText);
        var none = Find(v, SetMin);
        Assert.False(none.HasNote);
        Assert.Contains("responsabilidad", none.NoteText);
        Assert.Equal("", none.RecommendedText);
        loc.Language = "en";
        Assert.Equal("Recommended: Disabled", row.RecommendedText);
    }

    [Fact]
    public void ChangeAc_DoesNotCallReader_Again()
    {
        var v = Vm();
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000000 0x00000001 0x00000001" };
        var row = Find(v, SetMin);
        row.Ac = 100;
        Assert.Equal(1, reader.Reads);
        Assert.Equal(100u, row.Ac);
        Assert.False(row.HasError);
    }

    [Fact]
    public void ToggleHidden_UpdatesLocally_WithoutRereadingOrDroppingRow()
    {
        var v = Vm();
        var row = Find(v, SetBoost);
        row.ToggleHidden.Execute(null);
        Assert.False(row.Hidden);
        Assert.Equal(1, reader.Reads);
        Assert.Contains(Visible(v), r => r == row);
    }

    [Fact]
    public void ToggleHidden_WithShowHiddenFalse_RefreshesFilter()
    {
        var v = Vm();
        v.ShowHidden = false;
        var row = Find(v, SetMin);
        row.ToggleHidden.Execute(null); // hides it
        Assert.True(row.Hidden);
        Assert.DoesNotContain(Visible(v), r => r == row);
    }

    [Fact]
    public void ChangeAc_OutOfRange_NoWrite_SnapsBack()
    {
        var v = Vm();
        var row = Find(v, SetMin);
        row.Ac = 500;
        Assert.Empty(cmd.Calls);
        Assert.True(row.HasError);
        Assert.Equal(50u, row.Ac);
    }

    [Fact]
    public void CatalogOpticxSetting_IsValid_AndScreenKeepsActiveSchemeKey()
    {
        Func<string, string, IReadOnlyList<string>> validate = (sub, set) => CatalogValidator.Validate(new Catalog
        {
            Tweaks = new List<TweakDefinition>
            {
                new TweakDefinition
                {
                    Id = "t", Group = "g", Category = "c", Risk = "low", Type = "toggle", Profiles = new List<string>(),
                    Name = new LocalizedText { Es = "n", En = "n" }, Does = new LocalizedText { Es = "d", En = "d" }, Tradeoff = new LocalizedText(),
                    Changes = new List<ChangeSpec> { new ChangeSpec { PowerSetting = new PowerSettingSpec { Subgroup = sub, Setting = set, Mode = "ac", Scheme = "opticx", Applied = "100", Default = "5" } } },
                },
            },
        });
        Assert.Empty(validate(SubCpu, SetMin));
        // The same setting spelled any other way is not a valid catalog entry, so it cannot save a second original.
        Assert.NotEmpty(validate(SubCpu.ToUpperInvariant(), SetMin));
        Assert.NotEmpty(validate("SUB_PROCESSOR", "PROCTHROTTLEMIN"));

        // The screen keeps the active-scheme 4-part key; catalog entries use the 5-part opticx key.
        var catalogKey = new PowerSettingChange(new PowerSettingSpec { Subgroup = SubCpu, Setting = SetMin, Mode = "ac" }, cmd).Key;
        var v = Vm();
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000000 0x00000001 0x00000001" };
        Find(v, SetMin).Ac = 100;
        Assert.Equal(new[] { catalogKey }, backup.Keys(Scope.Machine, "power-setting:"));
    }

    [Fact]
    public async Task FirstLoadWhileBusy_LoadsWhenRunnerIdle()
    {
        var gate = new TaskCompletionSource<bool>();
        var slow = new OperationRunner(a => { a(); return gate.Task; });
        var busy = slow.RunAsync(() => { });
        var v = Vm(slow);
        Assert.Equal(0, reader.Reads);
        Assert.Empty(Visible(v));
        gate.SetResult(true);
        await busy;
        Assert.Equal(1, reader.Reads);
        Assert.Equal(3, Visible(v).Count);
        var __ = slow.RunAsync(() => { }); // later idle transitions do not reload again
        Assert.Equal(1, reader.Reads);
    }

    [Fact]
    public void RestoreAll_AsksConfirmation_ThenRestores()
    {
        var v = Vm();
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000001 0x00000001" };
        v.RestoreAll.Execute(null);
        Assert.True(v.NothingToRestore);
        Assert.False(v.ShowRestoreConfirm);

        backup.SaveIfAbsent(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", "33");
        backup.SaveIfAbsent(Scope.Machine, "power-attr:" + SubCpu + ":" + SetBoost, "1");
        backup.SaveIfAbsent(Scope.Machine, "power-setting:garbage;calc:x:ac", "1");
        v.RestoreAll.Execute(null);
        Assert.Empty(cmd.Calls);
        Assert.False(v.NothingToRestore);
        Assert.True(v.ShowRestoreConfirm);
        Assert.Equal(2, v.PendingRestoreCount);

        v.ConfirmRestore.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setdcvalueindex SCHEME_CURRENT " + SubCpu + " " + SetMin + " 33");
        Assert.False(backup.TryGet(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", out _));
        Assert.False(v.ShowRestoreConfirm);
        Assert.Equal(0, v.PendingRestoreCount);
    }

    [Fact]
    public void RestoreAll_Cancel_DoesNothing()
    {
        var v = Vm();
        backup.SaveIfAbsent(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", "33");
        v.RestoreAll.Execute(null);
        Assert.True(v.ShowRestoreConfirm);
        v.CancelRestore.Execute(null);
        Assert.False(v.ShowRestoreConfirm);
        v.ConfirmRestore.Execute(null); // nothing pending any more
        Assert.Empty(cmd.Calls);
        Assert.True(backup.TryGet(Scope.Machine, "power-setting:" + SubCpu + ":" + SetMin + ":dc", out _));
    }

    [Fact]
    public void Reload_OldRowsNoLongerNotified_NewRowsAre()
    {
        var v = Vm();
        var old = Find(v, SetUsb);
        int oldEvents = 0, newCanExecute = 0;
        old.PropertyChanged += (s, e) => oldEvents++;
        old.ResetAc.CanExecuteChanged += (s, e) => oldEvents++;
        v.Reload.Execute(null);
        oldEvents = 0; // the old rows still belonged to the page while the reload ran
        var row = Find(v, SetUsb);
        Assert.NotSame(old, row);
        var names = new List<string>();
        row.PropertyChanged += (s, e) => names.Add(e.PropertyName);
        row.ResetAc.CanExecuteChanged += (s, e) => newCanExecute++;

        loc.Language = "es";
        Assert.Contains(nameof(PowerSettingRowViewModel.NoteText), names);
        Assert.Contains(nameof(PowerSettingRowViewModel.RecommendedText), names);
        cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000000 0x00000001 0x00000001" };
        Find(v, SetMin).Ac = 100; // runner goes busy and idle
        Assert.True(newCanExecute > 0);
        Assert.Equal(0, oldEvents);
    }

    const string RecommendNotes =
        SetUsb + ":\n  apply: { ac: 0 }\n" +
        SetMin + ":\n  apply: { ac: 100, laptop: skip }\n" +
        SetBoost + ":\n  apply: { ac: 2 }\n";

    static OpTicX.Engine.Overclock.HardwareInfo Pc(bool laptop) => new OpTicX.Engine.Overclock.HardwareInfo
    {
        IsLaptop = laptop, TotalRamBytes = 4L * 1073741824,
        Cpu = new OpTicX.Engine.Overclock.CpuInfo { Name = "Test CPU", Cores = 2, Threads = 4 },
    };

    [Fact]
    public void Recommended_Analyze_ShowsPlan_WritesNothing_UntilConfirmed()
    {
        File.WriteAllText(notesFile, RecommendNotes);
        var v = Vm(hw: new FakeHardware { Info = Pc(false) }, cpu: OpTicX.Engine.Analysis.ThermalState.Cold);
        v.ApplyRecommended.Execute(null);
        Assert.True(v.ShowRecommendConfirm);
        Assert.Equal(2, v.RecommendCount);
        Assert.Contains("Power.Desktop", v.RecommendAnalysis); // the test Localizer returns keys
        Assert.Contains("Test CPU (2 Power.Cores, 4 Power.Threads)", v.RecommendAnalysis);
        Assert.Contains("4 Power.RamGb", v.RecommendAnalysis);
        Assert.Contains("USB selective suspend: Enabled → Disabled", v.RecommendChanges);
        Assert.Contains("Minimum cores: 50 % → 100 %", v.RecommendChanges);
        Assert.Empty(v.RecommendSkipped); // boost is already at 2
        Assert.Empty(cmd.Calls);

        cmd.Default = new CommandResult { ExitCode = 0, Output = "381b4222-f694-41f0-9685-ff5bb260df2e " + PowerSchemeChange.OpticxGuid + " 0x00000000 0x00000001 0x00000001" };
        v.ConfirmRecommended.Execute(null);
        Assert.False(v.ShowRecommendConfirm);
        Assert.Contains(cmd.Calls, c => c.Value == "/setactive " + PowerSchemeChange.OpticxGuid);
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex " + PowerSchemeChange.OpticxGuid + " " + SubUsb + " " + SetUsb + " 0");
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex " + PowerSchemeChange.OpticxGuid + " " + SubCpu + " " + SetMin + " 100");
        Assert.DoesNotContain(cmd.Calls, c => c.Value.StartsWith("/setdcvalueindex"));
        Assert.True(backup.TryGet(Scope.Machine, "power-setting:opticx:" + SubCpu + ":" + SetMin + ":ac", out _)); // «Restaurar todo» can undo it
    }

    [Fact]
    public void Recommended_Laptop_SkipsLaptopUnsafeSettings()
    {
        File.WriteAllText(notesFile, RecommendNotes);
        var v = Vm(hw: new FakeHardware { Info = Pc(true) });
        v.ApplyRecommended.Execute(null);
        Assert.Contains("Power.Laptop", v.RecommendAnalysis);
        Assert.Equal(1, v.RecommendCount);
        Assert.Contains("Minimum cores: Power.SkipLaptop", v.RecommendSkipped);
    }

    [Fact]
    public void WindowsOption_GoesToBalanced_WithItsOwnBackup()
    {
        reader.Items[2].AcWindows = 5;
        var v = Vm(hw: new FakeHardware { Info = Pc(false) });
        v.ApplyRecommended.Execute("windows");
        Assert.Equal(new[] { "Minimum cores: 50 % → 5 %" }, v.RecommendChanges);
        cmd.Default = new CommandResult { ExitCode = 0, Output = PowerSchemeChange.OpticxGuid + " 381b4222-f694-41f0-9685-ff5bb260df2e 0x00000000 0x00000001 0x00000001" };
        v.ConfirmRecommended.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setactive " + PowerSchemeChange.BalancedGuid);
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex " + PowerSchemeChange.BalancedGuid + " " + SubCpu + " " + SetMin + " 5");
        Assert.True(backup.TryGet(Scope.Machine, "power-setting:balanced:" + SubCpu + ":" + SetMin + ":ac", out _));
        Assert.True(backup.TryGet(Scope.Machine, "power-scheme", out _));
    }

    [Fact]
    public void BalancePlan_AlsoWritesBatteryValues_InItsOwnPlan_AndCanBeUndone()
    {
        var v = Vm(hw: new FakeHardware { Info = Pc(true) });
        Assert.Equal(new[] { "windows", "equilibrio", "opticx", "ultra" }, v.Options.Select(o => o.Id));
        v.ApplyRecommended.Execute("equilibrio");
        Assert.Contains("Minimum cores: 50 % → 5 %", v.RecommendChanges);
        Assert.Contains("Minimum cores (Power.OnBattery): 50 % → 5 %", v.RecommendChanges);
        Assert.Equal("Power.Safety.equilibrio", v.RecommendSafety);
        Assert.Empty(cmd.Calls);
        var plan = PowerSchemeChange.Own("equilibrio").Guid;
        cmd.Default = new CommandResult { ExitCode = 0, Output = "381b4222-f694-41f0-9685-ff5bb260df2e " + plan + " 0x00000000 0x00000001 0x00000001" };
        v.ConfirmRecommended.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setactive " + plan);
        foreach (var mode in new[] { "ac", "dc" })
        {
            Assert.Contains(cmd.Calls, c => c.Value == "/set" + mode + "valueindex " + plan + " " + SubCpu + " " + SetMin + " 5");
            var key = "power-setting:equilibrio:" + SubCpu + ":" + SetMin + ":" + mode;
            Assert.True(backup.TryGet(Scope.Machine, key, out _));
            Assert.Equal(key, PowerBackupKeys.ChangeFor(key, cmd, reg).Key);
        }
    }

    [Theory]
    [InlineData(true, "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1", 1, "Power.Heat.Brake", true)]
    [InlineData(true, "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b3", 1, "Power.Heat.BrakeCool", false)] // OpTicX Equilibrio already
    [InlineData(true, "381b4222-f694-41f0-9685-ff5bb260df2e", 1, "Power.Heat.BrakeCool", false)]
    [InlineData(true, "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1", 40, null, false)] // long ago
    [InlineData(false, "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1", 1, null, false)] // a desktop
    public void ALaptopThatHeldItsCardBack_IsOfferedTheCoolerPlan(bool laptop, string scheme, int days, string text, bool offers)
    {
        foreach (var i in reader.Items) i.Scheme = scheme;
        OpTicX.Engine.SystemAccess.BrakeFile.Write(Path.Combine(dir, "brake.txt"), new OpTicX.Engine.SystemAccess.BrakeEpisode { At = DateTime.Now.AddDays(-days), Seconds = 73, CpuC = 99 });
        var v = Vm(laptop: laptop);
        Assert.Equal(text, v.HeatText); Assert.Equal(text != null, v.HasHeat); Assert.Equal(offers, v.HeatOffersPlan);
    }

    [Fact]
    public void AHotLaptop_IsOfferedTheCoolerPlan_AndACoolOneIsNot()
    {
        foreach (var i in reader.Items) i.Scheme = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1";
        var v = Vm(cpu: OpTicX.Engine.Analysis.ThermalState.Hot, laptop: true); Assert.Equal("Power.Heat.Hot", v.HeatText); Assert.True(v.HeatOffersPlan);
        v.ApplyRecommended.Execute("equilibrio"); Assert.True(v.ShowRecommendConfirm); Assert.DoesNotContain(cmd.Calls, c => c.Value.StartsWith("/set")); // shown first, nothing written
        Assert.False(Vm(cpu: OpTicX.Engine.Analysis.ThermalState.Cold, laptop: true).HasHeat); Assert.False(Vm(laptop: true).HasHeat);
    }

    [Theory]
    [InlineData(OpTicX.Engine.Analysis.ThermalState.Cold, "1")]
    [InlineData(OpTicX.Engine.Analysis.ThermalState.Hot, null)]
    public void UltraPlan_PushesEveryPolicy_ButLetsAHotProcessorRest(OpTicX.Engine.Analysis.ThermalState cpu, string idle)
    {
        const string Idle = "5d76a2ca-e8c0-402f-a133-2158492d58ad", Hold = "d8edeb9b-95cf-4f95-a73c-b061973693c8";
        File.WriteAllText(notesFile, Idle + ":\n  apply: { ac: 1 }\n" + SetMin + ":\n  apply: { ac: 100 }\n");
        reader.Items.Add(new PowerSettingInfo { SubgroupGuid = SubCpu, SettingGuid = Idle, Name = "Idle", Ac = 0, Dc = 0, Options = new[] { new PowerOption { Value = 0, Name = "on" }, new PowerOption { Value = 1, Name = "off" } } });
        reader.Items.Add(new PowerSettingInfo { SubgroupGuid = SubCpu, SettingGuid = Hold, Name = "Hold", Ac = 1, Dc = 1, Min = 1, Max = 100 });
        var v = Vm(hw: new FakeHardware { Info = Pc(true) }, cpu: cpu);
        v.ApplyRecommended.Execute("ultra");
        Assert.Equal("Power.Safety.ultra Power.Safety.ultraLaptop", v.RecommendSafety);
        Assert.Equal(idle == null, v.RecommendSkipped.Contains("Idle: Power.SkipHot"));
        var plan = PowerSchemeChange.Own("ultra").Guid;
        cmd.Default = new CommandResult { ExitCode = 0, Output = "381b4222-f694-41f0-9685-ff5bb260df2e " + plan + " 0x00000000 0x00000002 0x00000002" };
        v.ConfirmRecommended.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex " + plan + " " + SubCpu + " " + Hold + " 100");
        Assert.Contains(cmd.Calls, c => c.Value == "/setacvalueindex " + plan + " " + SubCpu + " " + SetMin + " 100");
        Assert.Equal(idle != null, cmd.Calls.Any(c => c.Value.Contains(Idle) && c.Value.StartsWith("/setac")));
        Assert.DoesNotContain(cmd.Calls, c => c.Value.StartsWith("/setdc"));
    }

    [Fact]
    public void Recommended_NothingToChange_ShowsMessage_AndCannotConfirm()
    {
        File.WriteAllText(notesFile, SetUsb + ":\n  apply: { ac: 1 }\n");
        foreach (var i in reader.Items) i.Scheme = PowerSchemeChange.OpticxGuid;
        var v = Vm();
        v.ApplyRecommended.Execute(null);
        Assert.True(v.NothingToRecommend);
        Assert.False(v.ConfirmRecommended.CanExecute(null));
        Assert.Contains("Power.Desktop", v.RecommendAnalysis); // the test Localizer returns keys // no hardware source: still analyzed as desktop
    }

    [Fact]
    public void Tabs_OneViewPerGroup_AndEachSettingSaysIfItIsGood()
    {
        var v = Vm();
        Assert.True(v.IsSummary); Assert.Equal(new[] { "summary", "processor", "other" }, v.Tabs.Select(t => t.Id)); Assert.Empty(v.CurrentRows);
        v.SetTab.Execute("processor"); Assert.True(v.IsList); Assert.Equal(2, v.CurrentRows.Count); Assert.All(v.CurrentRows, r => Assert.Equal("neutral", r.State));
        v.SetTab.Execute("other"); var usb = Assert.Single(v.CurrentRows); Assert.Equal("improve", usb.State);
        cmd.Default = new CommandResult { Output = "0x00000000 0x00000001 0x00000001" };
        usb.UseBest.Execute(null); Assert.Equal("good", usb.State); Assert.False(usb.UseBest.CanExecute(null));
        v.Search = "boost"; Assert.Equal(SetBoost, Assert.Single(v.CurrentRows).Info.SettingGuid); // a search looks in every tab
    }
}
