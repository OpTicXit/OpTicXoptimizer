using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class BiosViewModelTests
{
    class FakeFw : IFirmwareSource { public FirmwareInfo Info; public FirmwareInfo Read() => Info; }
    class NoHw : IHardwareSource { public HardwareInfo Read() => new HardwareInfo(); }

    readonly FakeCommandRunner run = new FakeCommandRunner();
    readonly List<string> toasts = new List<string>();
    readonly List<string> asked = new List<string>();
    bool answer = true;

    static Localizer Loc() => new Localizer(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName(), "language.txt"), new System.Globalization.CultureInfo("en-US"));

    static LocalizedText T(string s) => new LocalizedText { Es = s, En = s };

    async System.Threading.Tasks.Task<BiosViewModel> Make(FirmwareInfo fw)
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        var content = new BiosContent { Items = new[] { "xmp-expo", "secure-boot", "resizable-bar" }.Select(id => new BiosItem { Id = id, Name = T(id), What = T("w"), Advice = T("a"), Where = T("x") }).ToList() };
        var vm = new BiosViewModel(new FakeFw { Info = fw }, new NoHw(), null, content, run, q => { asked.Add(q); return answer; }, null, Loc(), toasts.Add, () => new DateTime(2026, 12, 7));
        Assert.True(await vm.LoadTask.InTime());
        return vm;
    }

    [Theory]
    [InlineData("ASUSTeK COMPUTER INC.", "https://www.asus.com/support/")]
    [InlineData("Micro-Star International Co., Ltd.", "https://www.msi.com/support")]
    [InlineData("Gigabyte Technology Co., Ltd.", "https://www.gigabyte.com/Support")]
    [InlineData("HP", "https://support.hp.com/drivers")]
    [InlineData("To Be Filled By O.E.M.", null)]
    [InlineData(null, null)]
    public async System.Threading.Tasks.Task Bios_SupportOpensTheMakersSite_OrIsNotOffered(string maker, string url)
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        var opened = new List<string>();
        var vm = new BiosViewModel(new FakeFw { Info = new FirmwareInfo { BoardMaker = maker, BoardModel = "X870" } }, new NoHw(), null, null, run, q => true, null, Loc(), toasts.Add, null, null, opened.Add);
        Assert.True(await vm.LoadTask.InTime());
        Assert.Equal(url != null, vm.HasSupport);
        vm.OpenSupport.Execute(null);
        Assert.Equal(url == null ? new string[0] : new[] { url }, opened);
        Assert.Equal(url == null ? 0 : 1, toasts.Count);
        Assert.Empty(run.Calls);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_RowsShowTheMakersNameAndValue()
    {
        var vm = await Make(new FirmwareInfo { Uefi = true, Settings = new Dictionary<string, string> { ["Secure Boot"] = "Disable", ["XMP Profile"] = "Disabled" } });
        Assert.Equal("Bios.List.Read", vm.ListText); // the test localizer has no strings: keys come back
        var content = new BiosContent { Items = new List<BiosItem> { new BiosItem { Id = "xmp-expo", Name = T("x"), What = T("w"), Advice = T("a"), Where = T("x"), Match = "XMP", Windows = "cpu-idle-off" },
                                                                   new BiosItem { Id = "aspm", Name = T("p"), What = T("w"), Advice = T("a"), Where = T("x"), Match = "ASPM" } } };
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        string opened = null;
        var vm2 = new BiosViewModel(new FakeFw { Info = new FirmwareInfo { Settings = new Dictionary<string, string> { ["XMP Profile"] = "Disabled" } } }, new NoHw(), null, content, run, q => true, null, Loc(), toasts.Add, () => new DateTime(2026, 12, 7), id => opened = id);
        Assert.True(await vm2.LoadTask.InTime());
        var xmp = vm2.Items.Single(i => i.Id == "xmp-expo");
        Assert.Equal("Bios.Found", xmp.Found);
        Assert.True(xmp.HasWindows);
        vm2.OpenWindows.Execute(xmp.WindowsId); Assert.Equal("cpu-idle-off", opened);
        Assert.Equal(BiosState.NotApplicable, vm2.Items.Single(i => i.Id == "aspm").State);
        Assert.False(vm2.Items.Single(i => i.Id == "aspm").HasFound);
    }

    string[] Calls() => run.Calls.Select(c => c.Key + "|" + c.Value).ToArray();

    [Fact] public async System.Threading.Tasks.Task Bios_SearchAndDone_AreKept()
    {
        var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName(), "done.txt");
        var vm = await Make(new FirmwareInfo { Uefi = true }); vm.DoneFile = f;
        vm.Items.Single(i => i.Id == "secure-boot").Done = true;
        vm.Search = "SECURE"; Assert.Equal("secure-boot", vm.Items.Single().Id); Assert.True(vm.Items.Single().Done);
        var again = await Make(new FirmwareInfo { Uefi = true }); again.DoneFile = f;
        Assert.Equal(new[] { "secure-boot" }, again.Items.Where(i => i.Done).Select(i => i.Id));
        System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(f), true);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_Reboot_Confirmed_RunsShutdownFw()
    {
        var vm = await Make(new FirmwareInfo { Uefi = true });
        Assert.True(vm.RebootToFirmware.CanExecute(null));
        vm.RebootToFirmware.Execute(null);
        Assert.Single(asked);
        Assert.Equal(new[] { "shutdown.exe|/r /fw /t 5" }, Calls());
        Assert.Empty(toasts);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_Reboot_Declined_RunsNothing()
    {
        answer = false;
        var vm = await Make(new FirmwareInfo { Uefi = true });
        vm.RebootToFirmware.Execute(null);
        Assert.Single(asked);
        Assert.Empty(run.Calls);
    }

    [Theory, InlineData(false), InlineData(null)]
    public async System.Threading.Tasks.Task Bios_Reboot_LegacyOrUnknown_CannotExecute_AndRunsNothing(bool? uefi)
    {
        var vm = await Make(new FirmwareInfo { Uefi = uefi });
        Assert.False(vm.RebootToFirmware.CanExecute(null));
        vm.RebootToFirmware.Execute(null);
        Assert.Empty(asked);
        Assert.Empty(run.Calls);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_Reboot_Fails_ShowsToast()
    {
        run.Default = new CommandResult { ExitCode = 1, Output = "denied" };
        var vm = await Make(new FirmwareInfo { Uefi = true });
        vm.RebootToFirmware.Execute(null);
        Assert.Single(toasts);
        Assert.Contains("denied", toasts[0]);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_Items_StatesFromFirmware_AndMissingValuesAreDashes()
    {
        var vm = await Make(new FirmwareInfo { SecureBoot = false, BoardMaker = "ASUS" });
        Assert.Equal(new[] { "secure-boot", "xmp-expo", "resizable-bar" }, vm.Items.Select(i => i.Id).ToArray()); // what to change first
        Assert.Equal(BiosState.Check, vm.Items[0].State);
        Assert.Equal(BiosState.Unknown, vm.Items[1].State); // no RAM modules read
        Assert.True(vm.Items[1].HasGuide);
        Assert.Equal(BiosState.Unknown, vm.Items[2].State);
        Assert.Equal("ASUS", vm.Board);
        Assert.Equal("—", vm.Bios);
        Assert.Equal("—", vm.BiosDate);
        Assert.Equal("—", vm.BootMode);
    }

    [Fact] public async System.Threading.Tasks.Task Bios_FirmwareThrows_PageStillLoads()
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        var vm = new BiosViewModel(new Throwing(), null, null, null, run, q => true, null, Loc(), toasts.Add, null);
        Assert.True(await vm.LoadTask.InTime());
        Assert.False(vm.CanReboot);
        Assert.Empty(vm.Items);
    }

    class Throwing : IFirmwareSource { public FirmwareInfo Read() => throw new InvalidOperationException("wmi"); }
}
