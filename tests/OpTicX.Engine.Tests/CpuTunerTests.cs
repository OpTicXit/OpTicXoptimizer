using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Power;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class CpuTunerTests : IDisposable
{
    const string Boost = "be337238-0d82-4146-a960-4f3749d470c7", Epp = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", Min = "893dee8e-2bef-41e0-89c6-b55d0929964c", Sub = "54533251-82be-4824-96c1-47b60b740d00";
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-tune-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    static PowerSettingInfo Range(string id, uint ac) => new PowerSettingInfo { SubgroupGuid = Sub, SettingGuid = id, Name = id.Substring(0, 4), Ac = ac, Min = 0, Max = 100 };
    static PowerSettingInfo[] Pc() => new[]
    {
        new PowerSettingInfo { SubgroupGuid = Sub, SettingGuid = Boost, Name = "boost", Ac = 2, Options = new[] { new PowerOption { Value = 1, Name = "on" }, new PowerOption { Value = 2, Name = "aggressive" } } },
        Range(Epp, 50), Range(Min, 100),
    };

    // A made-up PC: how fast it goes with each value.
    readonly Dictionary<string, uint> live = new Dictionary<string, uint>();
    Func<Dictionary<string, uint>, double> speed = _ => 1;
    int runs; readonly List<string> written = new List<string>();
    CpuScore Bench() { runs++; var v = speed(live); return new CpuScore { All = 100 * v, One = 10 * v, Burst = 5 * v }; }
    CpuTuner Tuner(PowerSettingInfo[] pc, Func<TuneStop> stop = null)
    {
        foreach (var s in pc) live[s.SettingGuid] = s.Ac;
        return new CpuTuner((s, v) => { live[s.SettingGuid] = v; written.Add(s.Name + "=" + v); }, Bench, stop ?? (() => TuneStop.None));
    }

    [Fact]
    public void KeepsOnlyWhatMeasuresFaster_EvenIfItIsLessAggressive()
    {
        // This one overheats: a lower minimum speed is faster, and so is EPP 0.
        speed = l => 1 + (l[Epp] == 0 ? 0.04 : 0) + (l[Min] == 5 ? 0.05 : 0) - (l[Boost] == 1 ? 0.1 : 0);
        var pc = Pc(); int last = 0, total = 0;
        var r = Tuner(pc).Run(pc, (d, t) => { last = d; total = t; });
        Assert.Equal(new[] { "3668 50>0", "893d 100>5" }, r.Changes.Select(c => c.Setting.Name + " " + c.From + ">" + c.To));
        Assert.Equal(9, r.Gain, 1); Assert.Equal(CpuTuner.MinGain, r.Margin); Assert.Equal(6, r.Tested); // boost 1; EPP 0, 20, 40; minimum 50, 5
        Assert.Equal(0u, live[Epp]); Assert.Equal(5u, live[Min]); Assert.Equal(2u, live[Boost]); Assert.DoesNotContain("boost=4", written); // not accepted by this PC
        Assert.Equal(total, last);
    }

    [Fact]
    public void NothingBetter_PutsEverythingBack()
    {
        speed = l => l[Epp] == 0 ? 1.01 : 1; // under the margin
        var pc = Pc(); var r = Tuner(pc).Run(pc);
        Assert.Empty(r.Changes); Assert.All(pc, s => Assert.Equal(s.Ac, live[s.SettingGuid]));
    }

    [Fact]
    public void ALuckyRunDoesNotCount()
    {
        speed = l => runs == 6 ? 1.2 : 1; // one good number that does not repeat
        var pc = Pc(); var r = Tuner(pc).Run(pc);
        Assert.Empty(r.Changes); Assert.Equal(50u, live[Epp]); Assert.Equal(100u, live[Min]);
    }

    [Theory]
    [InlineData(0)] [InlineData(5)] [InlineData(11)]
    public void Stopped_OrBroken_PutsEverythingBack(int after)
    {
        speed = l => l[Epp] == 0 ? 1.1 : 1;
        var pc = Pc(); var r = Tuner(pc, () => runs >= after ? TuneStop.TooHot : TuneStop.None).Run(pc);
        Assert.Equal(TuneStop.TooHot, r.Stop); Assert.Empty(r.Changes); Assert.All(pc, s => Assert.Equal(s.Ac, live[s.SettingGuid]));
        runs = 0; speed = l => runs > 5 ? throw new IOException() : 1.0;
        Assert.Throws<IOException>(() => Tuner(pc).Run(pc)); Assert.All(pc, s => Assert.Equal(s.Ac, live[s.SettingGuid]));
    }

    // powercfg that remembers what it is told.
    class Powercfg : ICommandRunner
    {
        public readonly Dictionary<string, uint> Values = new Dictionary<string, uint>();
        public CommandResult Run(string exe, string args)
        {
            var p = args.Split(' ');
            if (p[0] == "/setacvalueindex") Values[p[3]] = uint.Parse(p[4]);
            var o = p[0] == "/qh" ? "0x00000000 0x" + Values[p[p.Length - 1]].ToString("x8") + " 0x00000000" : "";
            return new CommandResult { Output = o };
        }
    }
    class Reader : IPowerSettingsReader
    {
        public Powercfg P;
        public IReadOnlyList<PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors) { errors = new string[0]; var pc = Pc(); foreach (var s in pc) s.Ac = P.Values[s.SettingGuid]; return pc; }
    }

    [Fact]
    public async Task Page_SetsRemembersAndGoesBack()
    {
        var p = new Powercfg(); foreach (var s in Pc()) p.Values[s.SettingGuid] = s.Ac;
        var ctx = new CliContext { Commands = p, TunedFile = Path.Combine(dir, "tuned.txt"), EnsureDataDir = d => Directory.CreateDirectory(d), Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), _ => new IChange[0], _ => true, _ => { }, () => false) };
        var answer = false; double? temp = 70; var battery = false; var refreshed = 0;
        var vm = new TunerViewModel(ctx, new Reader { P = p }, new OperationRunner(), new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), _ => answer, () => battery, () => refreshed++)
        { CpuTemp = () => temp, Bench = stop => { var v = p.Values[Epp] == 0 ? 1.1 : 1; return stop() ? null : new CpuScore { All = v, One = v, Burst = v }; } };
        async Task Go() { vm.Start.Execute(null); await vm.Current; }

        await Go(); Assert.Equal(50u, p.Values[Epp]); // said no
        answer = true; battery = true; await Go(); Assert.Equal("Analysis.Battery", vm.Message);
        battery = false; temp = 100; await Go(); Assert.Equal("Tune.Stop.TooHot", vm.Message); Assert.Equal(50u, p.Values[Epp]); Assert.Empty(PowerBackupKeys.Saved(ctx.Engine));
        temp = 70; await Go();
        Assert.Equal("Tune.Better", vm.Message); Assert.True(vm.CanUndo); Assert.Equal(0u, p.Values[Epp]); Assert.Equal(100u, p.Values[Min]); Assert.Equal(2, vm.Lines.Count);
        Assert.Single(PowerBackupKeys.Saved(ctx.Engine)); // only what stayed changed can be restored
        Assert.Equal(0u, TunerViewModel.Tuned(ctx)[Epp]);
        vm.Undo.Execute(null); await vm.Current; Assert.Equal(50u, p.Values[Epp]); Assert.Empty(TunerViewModel.Tuned(ctx)); Assert.False(vm.CanUndo); Assert.True(refreshed >= 2);

        var n = 0; vm.Bench = stop => { var v = n++ % 2 == 0 ? 1.3 : 1; return new CpuScore { All = v, One = v, Burst = v }; }; // only noise
        await Go(); Assert.Equal("Tune.Noisy", vm.Message); Assert.False(vm.CanUndo); Assert.Equal(50u, p.Values[Epp]);
    }

    [Fact]
    public void Bench_GivesNumbers_AndStops()
    {
        Assert.Null(CpuBench.Run(() => true));
        var calls = 0; Assert.Null(CpuBench.Run(() => ++calls > 3));
    }
}
