using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

public class SettingsViewModelTests
{
    static Localizer Loc() => new Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt"), new CultureInfo("en-US"));

    class Rig
    {
        public int RevertCalls, Refreshes; public List<string> Told = new List<string>();
        public SettingsViewModel Vm;
        public Rig(bool confirmAnswer, Func<int> revert)
        {
            Vm = new SettingsViewModel(Loc(), null, () => true, 19045, _ => confirmAnswer,
                () => { RevertCalls++; return revert(); }, Told.Add, () => Refreshes++,
                new OperationRunner(a => { a(); return Task.CompletedTask; }));
        }
    }

    [Fact] public async Task RevertAll_Declined_DoesNothing()
    {
        var r = new Rig(false, () => 0);
        await r.Vm.RevertAllAsync();
        Assert.Equal(0, r.RevertCalls); Assert.Empty(r.Told); Assert.Equal(0, r.Refreshes);
    }

    [Fact] public async Task RevertAll_Ok_TellsDoneAndRefreshes()
    {
        var r = new Rig(true, () => 0);
        await r.Vm.RevertAllAsync();
        Assert.Equal(1, r.RevertCalls); Assert.Equal(new[] { "Settings.RevertAllDone" }, r.Told); Assert.Equal(1, r.Refreshes);
    }

    [Fact] public async Task RevertAll_Failure_TellsFailed()
    {
        var r = new Rig(true, () => 1);
        await r.Vm.RevertAllAsync();
        Assert.Equal(new[] { "Settings.RevertAllFailed" }, r.Told);
        var t = new Rig(true, () => throw new InvalidOperationException("boom"));
        await t.Vm.RevertAllAsync();
        Assert.Equal(new[] { "Settings.RevertAllFailed" }, t.Told);
    }

    [Fact] public void Exposes_Admin_Build_And_Folders()
    {
        var vm = new Rig(true, () => 0).Vm;
        Assert.True(vm.IsAdmin); Assert.Equal(19045, vm.WindowsBuild);
        Assert.EndsWith("OpTicXoptimizer", vm.DataFolder); Assert.EndsWith("OpTicXoptimizer", vm.UserFolder);
    }
}
