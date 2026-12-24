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
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

public class LiveSessionTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-live-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry reg = new FakeRegistry();
    readonly CliContext ctx;
    readonly Catalog catalog = new Catalog();
    string broken;

    static readonly LocalizedText L = new LocalizedText { Es = "x", En = "x" };
    static TweakDefinition T(string id, string exclusive = null, params string[] profiles) => new TweakDefinition { Id = id, Type = "toggle", Group = id, Category = "gaming", Risk = "low", Windows = new BuildRange { Min = 19045 }, Does = L, Benefit = L, Tradeoff = L, Evidence = new Evidence { Status = "pending" }, Sources = new List<string> { "https://learn.microsoft.com/" }, Exclusive = exclusive, Profiles = profiles.ToList(), Name = new LocalizedText { Es = id, En = id },
        Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\" + id, Name = "v", Kind = "dword", Applied = "1", Default = "0" } } } };

    public LiveSessionTests()
    {
        Directory.CreateDirectory(dir);
        catalog.Tweaks.AddRange(new[] { T("audio-ducking-off"), T("gamedvr-off", null, "seguro", "competitivo", "extremo", "torneo", "hardcore"), T("opticx-power-plan", "power-plan"), T("ultimate-performance-plan", "power-plan"), T("delivery-optimization-off"), T("discord-low-priority"), T("win32-priority") });
        ctx = New();
    }
    public void Dispose() => Directory.Delete(dir, true);

    // A new context over the same files = the app opened again.
    CliContext New()
    {
        var c = new CliContext { Catalog = catalog, Registry = reg, ProfileFile = Path.Combine(dir, "profile.txt"),
            Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), t => { if (t.Id == broken) throw new IOException("no"); return new ChangeFactory(reg, null, null, null).Create(t); }, _ => true, _ => { }) };
        c.Engine.Tweaks = catalog.Tweaks; c.Live = new LiveSession(c, Path.Combine(dir, "live.txt"));
        return c;
    }
    TweakDefinition Get(string id) => catalog.Tweaks.Single(t => t.Id == id);
    string[] On() => catalog.Tweaks.Where(t => ctx.Engine.Detect(t) == TweakState.Applied).Select(t => t.Id).ToArray();

    [Fact]
    public void PutsBackOnlyWhatItChanged_AlsoAfterAPowerCut()
    {
        ctx.Engine.Apply(Get("gamedvr-off")); ctx.Engine.Apply(Get("discord-low-priority")); ctx.Engine.Apply(Get("win32-priority"));
        var before = On();
        Assert.Empty(ctx.Live.Start(true)); Assert.True(ctx.Live.Active && ctx.Live.Streaming);
        Assert.Equal(new[] { "audio-ducking-off", "gamedvr-off", "opticx-power-plan", "delivery-optimization-off", "win32-priority" }, On());
        Assert.Equal(new[] { "audio-ducking-off", "opticx-power-plan", "delivery-optimization-off" }, ctx.Live.Changed.Where(c => c.Value).Select(c => c.Key));
        var again = New(); Assert.Empty(again.Live.Start(true)); Assert.Empty(again.Live.End()); // a second start adds nothing
        Assert.False(ctx.Live.Active); Assert.Equal(before, On()); Assert.Empty(ctx.Live.End());
    }

    [Fact]
    public void Record_LeavesTheUploadAlone_AndTheOtherPowerPlan()
    {
        ctx.Engine.Apply(Get("ultimate-performance-plan"));
        ctx.Live.Start(false); Assert.False(ctx.Live.Streaming);
        Assert.Equal(new[] { "audio-ducking-off", "gamedvr-off", "ultimate-performance-plan" }, On());
    }

    [Fact]
    public void Equilibrio_StaysOn()
    {
        var cmd = new FakeCommandRunner(); cmd.Results["powercfg.exe /getactivescheme"] = new OpTicX.Engine.SystemAccess.CommandResult { Output = "GUID: 5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b3" };
        Get("opticx-power-plan").Changes.Add(new ChangeSpec { PowerScheme = new PowerSchemeSpec { Applied = "opticx", Default = "balanced" } });
        ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), t => new IChange[] { new FakeChange(t.Id, "0", "1", "0") }, _ => true, _ => { });
        ctx.Commands = cmd; Assert.Empty(ctx.Live.Start(false));
        Assert.DoesNotContain(ctx.Live.Changed, c => c.Key == "opticx-power-plan"); Assert.Contains(ctx.Live.Changed, c => c.Key == "audio-ducking-off");
    }

    [Fact]
    public void WhatFailsIsTriedAgain()
    {
        ctx.Live.Start(false); broken = "gamedvr-off";
        Assert.Equal(new[] { "gamedvr-off" }, ctx.Live.End()); Assert.True(ctx.Live.Active);
        broken = null; Assert.Empty(ctx.Live.End()); Assert.False(ctx.Live.Active); Assert.Empty(On());
        broken = "gamedvr-off"; Assert.Equal(new[] { "gamedvr-off" }, ctx.Live.Start(false));
    }

    [Fact]
    public void AProfileAppliedMeanwhileKeepsItsOptions()
    {
        File.WriteAllText(ctx.ProfileFile, "seguro"); File.SetLastWriteTimeUtc(ctx.ProfileFile, DateTime.UtcNow.AddDays(-1));
        ctx.Live.Start(false); ctx.Live.End(); Assert.Empty(On()); // an old profile does not count
        ctx.Live.Start(false); File.SetLastWriteTimeUtc(ctx.ProfileFile, DateTime.UtcNow.AddMinutes(1));
        ctx.Live.End(); Assert.Equal(new[] { "gamedvr-off" }, On());
    }

    [Fact]
    public void RevertAll_ForgetsTheSession()
    {
        ctx.Engine.Apply(Get("discord-low-priority")); ctx.Live.Start(true);
        var output = new StringWriter(); Cli.Run(new[] { "--revert-all" }, ctx, output); Assert.Equal("", output.ToString());
        Assert.False(ctx.Live.Active); Assert.Empty(On());
    }

    [Fact]
    public async Task Page_EndsWhenObsCloses_NotBeforeItOpens()
    {
        var obs = false; ctx.ObsRunning = () => obs; var toasts = new List<string>();
        var vm = new StreamingViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), new OperationRunner(), _ => true, () => { }, toasts.Add);
        vm.OnShown(); await vm.Current;
        Assert.Equal("", vm.Rows[0].State); Assert.Equal(new[] { "Live.Stream", "Live.Record", "Tool.Refresh" }, vm.Actions.Select(a => a.Label));
        vm.Actions[1].Command.Execute(null); await vm.Current;
        Assert.Equal("Live.Title.Record", vm.Rows[0].Title); Assert.Equal("Live.Started", vm.Message); Assert.Equal("Live.End", vm.Actions[0].Label);
        vm.Watch(); await vm.Current; Assert.True(ctx.Live.Active);
        obs = true; vm.Watch(); await vm.Current; Assert.True(ctx.Live.Active);
        obs = false; vm.Watch(); await vm.Current;
        Assert.False(ctx.Live.Active); Assert.Empty(On()); Assert.Equal("Live.Ended", Assert.Single(toasts)); Assert.Equal("Live.Stream", vm.Actions[0].Label);
        vm.Actions[0].Command.Execute(null); await vm.Current; ctx.Live.Forget(); vm.Watch(); await vm.Current; Assert.Equal("", vm.Rows[0].State);
    }
}
