using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

public class ObsLogsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-obs-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry reg = new FakeRegistry();
    public ObsLogsTests() => Directory.CreateDirectory(dir);
    public void Dispose() => Directory.Delete(dir, true);

    static readonly DateTime Day = new DateTime(2026, 1, 31, 23, 50, 0);
    const string Start = "==== Recording Start ===============================================", Stop = "==== Recording Stop ================================================";
    const string Lag = "Output 'simple_file_output': Number of lagged frames due to rendering lag/stalls: ", Skip = "Video stopped, number of skipped frames due to encoding lag: ", Drop = "Output 'simple_stream': Number of dropped frames due to insufficient bandwidth/connection stalls: ";

    [Fact]
    public void Parse_OneRecording()
    {
        var s = Assert.Single(ObsLogs.Parse(new[] {
            "23:50:00.000: Running as administrator: false", "garbage", "23:50:01.000: [obs-nvenc: 'simple_video_recording'] settings:", "23:50:01.000: \trate_control: CQP",
            "23:59:00.000: " + Start, "00:01:00.000: " + Lag + "300 (7.5%)", "00:01:00.001: " + Skip + "40/4000 (1.0%)", "00:01:00.500: " + Stop }, Day));
        Assert.Equal(new DateTime(2026, 1, 31, 23, 59, 0), s.Start); Assert.Equal(120.5, s.Length.TotalSeconds, 3); // past midnight
        Assert.Equal(7.5, s.Lagged); Assert.Equal(1.0, s.Skipped); Assert.Equal(0, s.Dropped);
        Assert.True(s.Recorded); Assert.False(s.Streamed); Assert.False(s.CpuEncoder); Assert.False(s.Admin); Assert.Equal(ObsProblem.Gpu, s.Problem);
    }

    [Fact]
    public void Parse_StreamAndRecordingTogetherAreOneSession_AndTheRunningOneIsLeftOut()
    {
        var all = ObsLogs.Parse(new[] {
            "23:50:01.000: [x264 encoder: 'simple_video_stream'] settings:", "23:50:02.000: ==== Streaming Start ====", "23:50:03.000: " + Start, "23:51:00.000: " + Stop,
            "23:52:00.000: " + Drop + "900 (12.0%)", "23:52:01.000: ==== Streaming Stop ====", "23:52:01.100: " + Skip + "40/4000 (2,5%)", // the figure may come after the mark
            "23:53:00.000: " + Start, "23:53:30.000: " + Lag + "9 (99.0%)" }, Day);
        var s = Assert.Single(all);
        Assert.True(s.Streamed && s.Recorded && s.CpuEncoder); Assert.Equal(12, s.Dropped); Assert.Equal(2.5, s.Skipped); Assert.Equal(ObsProblem.Network, s.Problem); Assert.Equal(0, s.Lagged);
    }

    [Theory]
    [InlineData(1, 1, 1, ObsProblem.None)]
    [InlineData(2, 2, 2, ObsProblem.Gpu)]
    [InlineData(1, 3, 2, ObsProblem.Encoder)]
    public void Problem(double lagged, double skipped, double dropped, ObsProblem expected) => Assert.Equal(expected, new ObsSession { Lagged = lagged, Skipped = skipped, Dropped = dropped }.Problem);

    void Log(string name, string lag, string from = "10:00:00.000", string to = "10:30:00.000") => File.WriteAllLines(Path.Combine(dir, name + ".txt"), new[] { from + ": " + Start, to + ": " + Lag + "5 (" + lag + "%)", to + ": " + Stop });

    [Fact]
    public void Read_NewestFirst_SkipsShortOnesAndOtherFiles()
    {
        Log("2026-01-01 10-00-00", "1.0"); Log("2026-01-03 10-00-00", "3.0"); Log("2026-01-02 10-00-00", "2.0", "10:00:00.000", "10:00:05.000"); File.WriteAllText(Path.Combine(dir, "notes.txt"), "x");
        using (File.Open(Path.Combine(dir, "2026-01-03 10-00-00.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) // OBS still has it open
            Assert.Equal(new[] { 3.0, 1.0 }, ObsLogs.Read(dir).Select(s => s.Lagged));
        Assert.Empty(ObsLogs.Read(Path.Combine(dir, "missing"))); Assert.Empty(ObsLogs.Read(null));
    }

    [Fact]
    public void Admin_KeepsOtherCompatibilityOptions()
    {
        const string exe = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";
        reg.SetValue(@"HKLM\SOFTWARE\OBS Studio", "", @"C:\Program Files\obs-studio", RegistryValueKind.String);
        Assert.Equal(exe, ObsAdmin.FindExe(reg, f => f == exe)); Assert.Null(ObsAdmin.FindExe(reg, _ => false));
        Assert.Equal("~ RUNASADMIN", ObsAdmin.Change(exe, reg).AppliedValue);
        reg.SetValue(ObsAdmin.Root, exe, "~ HIGHDPIAWARE", RegistryValueKind.String); Assert.False(ObsAdmin.IsOn(exe, reg));
        var c = ObsAdmin.Change(exe, reg); Assert.Equal("~ HIGHDPIAWARE RUNASADMIN", c.AppliedValue);
        c.Write(c.AppliedValue); Assert.True(ObsAdmin.IsOn(exe, reg)); Assert.Equal(c.AppliedValue, ObsAdmin.Change(exe, reg).AppliedValue);
        Assert.Equal(c.Key, ObsAdmin.FromKey(c.Key, reg).Key); Assert.Null(ObsAdmin.FromKey(ObsAdmin.KeyPrefix + @"C:\other.exe", reg));
    }

    static TweakDefinition T(string id) => new TweakDefinition { Id = id, Name = new LocalizedText { Es = id, En = id }, Changes = new System.Collections.Generic.List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\" + id, Name = "v", Kind = "dword", Applied = "1", Default = "0" } } } };

    [Fact]
    public async Task Page_DiagnosesAndUndoes()
    {
        const string exe = @"C:\obs\bin\64bit\obs64.exe";
        Log("2026-01-01 10-00-00", "0.2"); Log("2026-01-03 10-00-00", "8.0");
        reg.SetValue(ObsAdmin.Root, exe, "~ HIGHDPIAWARE", RegistryValueKind.String);
        var catalog = new Catalog(); catalog.Tweaks.AddRange(new[] { T("gamedvr-off"), T("win32-priority") });
        var ctx = new CliContext { Catalog = catalog, Registry = reg, ObsLogDir = dir, ObsExe = exe,
            Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), t => new ChangeFactory(reg, null, null, null).Create(t), _ => true, _ => { }) };
        var changed = 0;
        var vm = new StreamingViewModel(ctx, new Localizer(Path.Combine(dir, "l.cfg"), new CultureInfo("es-ES")), new OperationRunner(), _ => true, () => changed++);
        vm.OnShown(); await vm.Current;
        ToolRow Row(string id) => vm.Rows.SingleOrDefault(r => r.Id == id);
        async Task Click(string id) { Row(id).Actions.Single().Command.Execute(null); await vm.Current; }
        Assert.Equal("Stream.Problem.Gpu", Row("verdict").Title); Assert.Equal(ToolState.Bad, Row("verdict").StateKind); Assert.Null(Row("dropped")); // nothing was streamed
        Assert.Equal("Stream.Problem.None", vm.Rows.Last().Note);
        Assert.Null(Row("win32-priority")); // off: nothing to warn about
        ctx.Engine.Apply(ctx.Catalog.Tweaks[1]); vm.Actions[0].Command.Execute(null); await vm.Current;
        Assert.Equal(ToolState.Warn, Row("win32-priority").StateKind); await Click("win32-priority"); Assert.Null(Row("win32-priority"));
        await Click("gamedvr-off"); Assert.Equal("Stream.On", Row("gamedvr-off").State);
        await Click("admin"); Assert.Equal("~ HIGHDPIAWARE RUNASADMIN", reg.GetValue(ObsAdmin.Root, exe)); Assert.Equal("Stream.Admin.Done", vm.Message);
        await Click("admin"); Assert.Equal("~ HIGHDPIAWARE", reg.GetValue(ObsAdmin.Root, exe)); Assert.Equal(4, changed);
        ctx.ObsLogDir = null; ctx.ObsExe = null; vm.Actions[0].Command.Execute(null); await vm.Current; Assert.Equal("Stream.NoObs", Row("none").Title); Assert.Null(Row("admin"));
    }
}
