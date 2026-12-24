using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class BrakeWatchTests
{
    bool playing = true, battery; ulong? ns = 0; DateTime now = new DateTime(2026, 12, 24, 4, 26, 35); double? cpu = 99; bool board; int reads, rests;
    readonly List<BrakeEpisode> told = new List<BrakeEpisode>(), grew = new List<BrakeEpisode>();

    BrakeWatch Watch()
    {
        var w = new BrakeWatch(() => playing, () => battery, () => { reads++; return ns; },
            () => new SensorSnapshot { CpuTempC = cpu, CpuTempFromBoard = board, Gpus = { new GpuSensors { TempC = 87 } } }, () => now, () => rests++);
        w.Braked += told.Add; w.Grew += grew.Add; w.Tick(); return w;
    }
    void Step(BrakeWatch w, double braked, int seconds = 5) { now = now.AddSeconds(seconds); if (ns != null) ns += (ulong)(braked * 1e9); w.Tick(); }

    [Fact]
    public void ALongBrake_IsToldOnce_AndKeepsGrowing()
    {
        var w = Watch(); Step(w, 0); Assert.Empty(told);
        Step(w, 5); Assert.Empty(told);
        Step(w, 5); var e = Assert.Single(told); Assert.Equal(10, e.Seconds, 1); Assert.Equal(99, e.CpuC); Assert.Equal(87, e.GpuC); Assert.Equal(new DateTime(2026, 12, 24, 4, 26, 40), e.At);
        for (var i = 0; i < 12; i++) Step(w, 5);
        Assert.Single(told); Assert.Equal(70, grew.Last().Seconds, 1); Assert.Equal(e.At, grew.Last().At);
        for (var i = 0; i < 24; i++) Step(w, 0); Step(w, 5); Step(w, 5); Assert.Single(told); // two minutes later: the same episode
        for (var i = 0; i < 400; i++) Step(w, 0); Step(w, 5); Step(w, 5); Assert.Equal(2, told.Count); // half an hour later: another
    }

    [Fact]
    public void ShortBrakes_TheCounterStartingAgain_AndASleepingPc_AreNotTold()
    {
        var w = Watch(); Step(w, 0.3); Step(w, 4); for (var i = 0; i < 20; i++) Step(w, 0.2); Assert.Empty(told);
        ns = 90_000_000_000; Step(w, 0); // whatever came before the first reading counts for that reading only, never more than the time gone by
        Assert.Empty(told);
        ns = 0; Step(w, 0); Assert.Empty(told); // the card slept
        Step(w, 500, 3600); Assert.Empty(told); // so did the PC
    }

    [Fact]
    public void OnlyAsksTheCard_WhilePlayingWithTheChargerIn_AndLetsGoAfterwards()
    {
        playing = false; var w = Watch(); Assert.Equal(0, reads); Assert.Equal(0, rests);
        playing = true; Step(w, 0); Assert.Equal(1, reads);
        battery = true; Step(w, 5); Step(w, 5); Step(w, 5); Assert.Equal(1, reads); Assert.Equal(1, rests); Assert.Empty(told);
        battery = false; Step(w, 0); Assert.Empty(told); // what was braked on battery does not count
    }

    [Fact]
    public void WithoutTheCounter_SaysNothing_AndABoardTemperatureIsNotTheProcessors()
    {
        ns = null; var w = Watch(); for (var i = 0; i < 5; i++) Step(w, 5); Assert.Empty(told);
        ns = 0; board = true; Step(w, 0); Step(w, 5); Step(w, 5); Assert.Null(Assert.Single(told).CpuC);
    }

    [Fact]
    public void TheEpisode_IsKeptInAFile()
    {
        var f = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "brake.txt");
        Assert.Null(BrakeFile.Read(f)); Assert.Null(BrakeFile.Read(null));
        BrakeFile.Write(f, new BrakeEpisode { At = now, Seconds = 73.4, GpuC = 87 });
        var e = BrakeFile.Read(f); Assert.Equal(now, e.At); Assert.Equal(73, e.Seconds); Assert.Null(e.CpuC); Assert.Equal(87, e.GpuC);
        File.WriteAllText(f, "broken|x"); Assert.Null(BrakeFile.Read(f)); Directory.Delete(Path.GetDirectoryName(f), true);
    }

    [Fact]
    public void UndervoltCheck_ComparesWithWhatTheDriverHas()
    {
        var saved = new[] { 0, 0, 188000, 98000, 0, -120000, -240000 };
        Assert.True(UndervoltCheck.IsOn(saved.Concat(new[] { 0, 0 }).ToArray(), saved)); Assert.True(UndervoltCheck.IsOn(saved.Select(x => x - 7000).ToArray(), saved));
        Assert.False(UndervoltCheck.IsOn(new int[7], saved)); Assert.True(UndervoltCheck.Factory(new int[7])); Assert.False(UndervoltCheck.Factory(saved));
        Assert.Null(UndervoltCheck.IsOn(null, saved)); Assert.Null(UndervoltCheck.IsOn(new int[3], saved)); Assert.Null(UndervoltCheck.IsOn(new int[7], null)); Assert.Null(UndervoltCheck.IsOn(new int[7], new int[7])); Assert.False(UndervoltCheck.Factory(null));
    }
}
