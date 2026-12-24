using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Tests;
using OpTicX.Engine.Update;
using Xunit;

public class UpdateViewModelTests
{
    static Localizer Loc() => new Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt"), new CultureInfo("en-US"));
    static UpdateChecker Checker(ReleaseInfo r, Exception e = null) => new UpdateChecker(new FakeUpdateSource { Release = r, Error = e }, new Version(0, 2, 0));

    readonly List<string> toasts = new List<string>(), started = new List<string>();

    UpdateViewModel Make(Func<UpdateChecker> checker, Func<AvailableUpdate, string> stage = null, OperationRunner runner = null) =>
        new UpdateViewModel(checker, stage ?? (u => "staging"), started.Add, runner ?? new OperationRunner(), Loc(), toasts.Add, null);

    [Fact]
    public async Task Newer_SetsAvailable()
    {
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")));
        await vm.CheckAsync(false);
        Assert.True(vm.HasUpdate);
        Assert.Equal("Update.Available", vm.StatusText); // no resources loaded: keys come back
        Assert.True(vm.Install.CanExecute(null));
    }

    [Fact]
    public async Task Silent_NoNetwork_ShowsNothing()
    {
        var vm = Make(() => Checker(null, new System.Net.WebException("offline")));
        await vm.CheckAsync(true);
        Assert.False(vm.HasUpdate);
        Assert.Equal("", vm.StatusText);
        Assert.Empty(toasts);
    }

    [Fact]
    public async Task Manual_NoNetwork_ShowsError()
    {
        var vm = Make(() => Checker(null, new System.Net.WebException("offline")));
        await vm.CheckAsync(false);
        Assert.Equal("Update.CheckFailed", vm.StatusText);
    }

    [Fact]
    public async Task UpToDate_Manual()
    {
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.2.0", "0.2.0")));
        await vm.CheckAsync(false);
        Assert.False(vm.Install.CanExecute(null));
        Assert.Equal("Update.UpToDate", vm.StatusText);
    }

    // The first click used to be lost while the app was looking by itself.
    [Fact]
    public async Task Click_during_the_silent_check_gets_its_answer()
    {
        var gate = new System.Threading.ManualResetEventSlim(); var checks = 0;
        var vm = Make(() => { checks++; gate.Wait(5000); return Checker(FakeUpdateSource.Full("v0.2.0", "0.2.0")); });
        var silent = vm.CheckAsync(true);
        Assert.Equal("Update.Check", vm.CheckText); Assert.Equal("", vm.StatusText);
        Assert.True(vm.Check.CanExecute(null));
        vm.Check.Execute(null);
        Assert.Equal("Update.CheckingShort", vm.CheckText); Assert.Equal("Update.Checking", vm.StatusText);
        Assert.False(vm.Check.CanExecute(null)); // one answer at a time
        gate.Set(); await silent;
        await WaitFor(() => toasts.Count == 1);
        Assert.Equal("Update.UpToDate", toasts[0]); Assert.Equal("Update.UpToDate", vm.StatusText);
        Assert.Equal("Update.Check", vm.CheckText); Assert.Equal(1, checks);
        Assert.True(vm.Check.CanExecute(null));
    }

    [Fact]
    public async Task Click_says_when_there_is_no_network_and_stays_quiet_when_the_banner_shows()
    {
        var release = (ReleaseInfo)null;
        var vm = Make(() => Checker(release, release == null ? new System.Net.WebException("offline") : null));
        vm.Check.Execute(null);
        await WaitFor(() => toasts.Count == 1);
        Assert.Equal("Update.CheckFailed", toasts[0]);
        release = FakeUpdateSource.Full("v0.3.0", "0.3.0");
        vm.Check.Execute(null);
        await WaitFor(() => vm.HasUpdate && !vm.IsWorking);
        Assert.Single(toasts);
    }

    [Fact]
    public async Task Back_from_the_tray_looks_again_only_after_a_while()
    {
        var checks = 0;
        var vm = Make(() => { checks++; return Checker(FakeUpdateSource.Full(checks < 2 ? "v0.2.0" : "v0.3.0", checks < 2 ? "0.2.0" : "0.3.0")); });
        await vm.CheckAsync(true);
        await vm.CheckAgainAsync(TimeSpan.FromMinutes(30)); Assert.Equal(1, checks);
        await vm.CheckAgainAsync(TimeSpan.Zero); Assert.Equal(2, checks); Assert.True(vm.HasUpdate);
        await vm.CheckAgainAsync(TimeSpan.Zero); Assert.Equal(2, checks); // already on offer
        Assert.Empty(toasts);
    }

    [Fact]
    public async Task Install_Staged_HandsOff()
    {
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")));
        await vm.CheckAsync(true);
        vm.Install.Execute(null);
        await WaitFor(() => started.Count == 1);
        Assert.Equal("staging", started[0]);
    }

    // The hand-off closes the app: a profile started during the download must not be cut in half.
    [Fact]
    public async Task Install_WaitsForWhatStartedDuringTheDownload()
    {
        var gate = new TaskCompletionSource<bool>();
        var runner = new OperationRunner(_ => gate.Task);
        Task profile = null; var download = new System.Threading.ManualResetEventSlim();
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")), u => { download.Wait(5000); return "staging"; }, runner);
        await vm.CheckAsync(false);
        vm.Install.Execute(null);
        profile = runner.RunAsync(() => { });
        download.Set();
        await Task.Delay(150);
        Assert.Empty(started); Assert.True(vm.IsWorking);
        gate.SetResult(true); await profile;
        for (var i = 0; i < 300 && started.Count == 0; i++) await Task.Delay(10);
        Assert.Equal(new[] { "staging" }, started);
    }

    [Fact]
    public async Task Install_Rejected_ToastsAndDoesNotHandOff()
    {
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")), u => throw new UpdateRejectedException("signature"));
        await vm.CheckAsync(true);
        vm.Install.Execute(null);
        await WaitFor(() => toasts.Count == 1);
        Assert.Equal("Update.Rejected.signature", toasts[0]);
        Assert.Empty(started);
    }

    [Fact]
    public async Task Install_DisabledWhileOperationRuns()
    {
        var runner = new OperationRunner();
        var vm = Make(() => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")), runner: runner);
        await vm.CheckAsync(true);
        var gate = new TaskCompletionSource<bool>();
        var op = runner.RunAsync(() => gate.Task.Wait());
        Assert.False(vm.Install.CanExecute(null));
        gate.SetResult(true);
        await op;
        Assert.True(vm.Install.CanExecute(null));
    }

    [Fact]
    public async Task Main_UpdateAddsNotification()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc(),
            updateChecker: () => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")));
        Assert.Equal(0, vm.NotificationCount);
        await vm.Updates.CheckAsync(true);
        Assert.Equal(1, vm.NotificationCount);
        Assert.Same(vm.Updates, vm.Settings.Updates);
    }

    [Fact]
    public async Task Main_UpdateBanner_ShowsOnEveryPage_UntilNotNow_AndANewCheckBringsItBack()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
        var vm = new MainViewModel(() => MainWindowSmokeTests.FakeCtx(dir), Loc(),
            updateChecker: () => Checker(FakeUpdateSource.Full("v0.3.0", "0.3.0")));
        Assert.False(vm.ShowUpdateBanner);
        await vm.Updates.CheckAsync(true);
        vm.Navigate.Execute(Page.Drivers);
        Assert.True(vm.ShowUpdateBanner);
        vm.HideUpdateBanner.Execute(null);
        Assert.False(vm.ShowUpdateBanner);
        vm.Navigate.Execute(Page.Home);
        Assert.False(vm.ShowUpdateBanner);
        Assert.Equal(1, vm.NotificationCount); // still offered by the bell and Ajustes
        await vm.Updates.CheckAsync(false); // "Buscar actualizaciones"
        Assert.True(vm.ShowUpdateBanner);
    }

    static async Task WaitFor(Func<bool> cond)
    {
        for (var i = 0; i < 200 && !cond(); i++) await Task.Delay(10);
        Assert.True(cond());
    }
}
