using System;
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

public class ObsSettingsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-obscfg-" + Guid.NewGuid().ToString("N"));
    readonly TweakEngine engine;
    bool open;
    const string Original = "[General]\r\nName=Mío\r\n\r\n[Output]\r\nMode=Simple\r\nBindIP=default\r\n\r\n[SimpleOutput]\r\nFilePath=C:\\\\Vídeos\r\nNVENCPreset2=p5\r\nStreamEncoder=x264\r\nRecEncoder=x264_lowcpu\r\n\r\n[Video]\r\nBaseCX=1920\r\nOutputCX=1280\r\nScaleType=bicubic\r\n\r\n[Hotkeys]\r\nA={\"bindings\":[{\"key\":\"X\"}]}\r\n";
    string Ini => Path.Combine(dir, "basic", "profiles", "Mío", "basic.ini");
    static readonly string[] Nv = { "obs_x264", "obs_qsv11_v2", "obs_nvenc_h264_tex" };

    public ObsSettingsTests()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Ini));
        File.WriteAllText(Path.Combine(dir, "global.ini"), "[Basic]\nProfileDir=Old\n"); File.WriteAllText(Path.Combine(dir, "user.ini"), "[Other]\nProfileDir=No\n[Basic]\nProfile=Mío\nProfileDir=Mío\n");
        File.WriteAllText(Ini, Original, new System.Text.UTF8Encoding(true));
        engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), _ => new IChange[0], _ => true, _ => { });
    }
    public void Dispose() => Directory.Delete(dir, true);
    ObsSettings Obs() => new ObsSettings(dir, () => open);
    ObsOption Get(string id, params string[] encoders) => Obs().List(engine, encoders, out _).SingleOrDefault(o => o.Id == id);
    void Set(ObsOption o) { foreach (var c in o.Changes) engine.SetValue(c, c.AppliedValue, "t"); }

    [Fact]
    public void ChangesOnlyItsLines_AndPutsBackTheSameFile()
    {
        var before = File.ReadAllBytes(Ini);
        foreach (var id in new[] { "encoder", "preset", "bitrate", "scale" }) { var o = Get(id, Nv); Assert.False(o.On); Set(o); Assert.True(Get(id, Nv).On && Get(id, Nv).CanUndo); }
        Assert.Equal(Original.Replace("BindIP=default\r\n", "BindIP=default\r\nDynamicBitrate=true\r\n").Replace("=p5", "=p4").Replace("=x264_lowcpu", "=nvenc").Replace("=x264", "=nvenc").Replace("bicubic", "bilinear"), File.ReadAllText(Ini));
        Assert.Equal(new[] { "basic.ini", "basic.ini.opticx.bak" }, Directory.GetFiles(Path.GetDirectoryName(Ini)).Select(Path.GetFileName).OrderBy(x => x));
        Obs().RevertAll(engine, (k, e) => throw e);
        Assert.Equal(before, File.ReadAllBytes(Ini)); Assert.Empty(engine.SavedKeys(Scope.User, ObsSettingChange.KeyPrefix));
    }

    [Fact]
    public void Encoder_OnlyWhatThisPcHas()
    {
        Assert.Null(Get("encoder", "obs_x264")); Assert.Null(Get("preset", Nv)); // x264 has no NVENC preset
        Assert.All(Get("encoder", "obs_x264", "obs_qsv11_v2").Changes, c => Assert.Equal("qsv", c.AppliedValue));
        File.WriteAllText(Ini, Original.Replace("StreamEncoder=x264", "StreamEncoder=nvenc_hevc"));
        Assert.EndsWith("|RecEncoder", Assert.Single(Get("encoder", Nv).Changes).Key); // the user's own choice stays
    }

    [Fact]
    public void AdvancedMode_LeavesTheEncoderAlone()
    {
        File.WriteAllText(Ini, Original.Replace("Mode=Simple", "Mode=Advanced").Replace("OutputCX=1280", "OutputCX=1920"));
        Assert.Equal("bitrate", Assert.Single(Obs().List(engine, Nv, out var advanced)).Id); Assert.True(advanced);
    }

    [Fact]
    public void ObsOpen_NothingIsWritten_AndTheOriginalIsKept()
    {
        Set(Get("bitrate")); var now = File.ReadAllBytes(Ini);
        open = true; Assert.Throws<InvalidOperationException>(() => Set(Get("scale")));
        var failed = 0; Obs().RevertAll(engine, (k, e) => failed++); Assert.Equal(1, failed); Assert.Equal(now, File.ReadAllBytes(Ini));
        open = false; Obs().RevertAll(engine, (k, e) => throw e); Assert.Equal(Original, File.ReadAllText(Ini));
    }

    [Theory]
    [InlineData(@"..\..\x")] [InlineData("..")] [InlineData(@"C:\x")] [InlineData("")]
    public void ProfileFolder_CannotLeaveObs(string name)
    {
        Assert.Throws<ArgumentException>(() => new ObsSettingChange(dir, name, "a", "b", "c", null));
        File.WriteAllText(Path.Combine(dir, "user.ini"), "[Basic]\nProfileDir=" + name + "\n"); Assert.Null(Obs().Profile());
    }

    [Fact]
    public void MissingSectionIsAdded()
    {
        File.WriteAllText(Ini, "[General]\nName=x\n"); Set(Get("bitrate"));
        Assert.Equal("[General]\nName=x\n\n[Output]\nDynamicBitrate=true\n".Replace("x\n\n[", "x\n[").TrimEnd(), File.ReadAllText(Ini).Replace("x\n\n[", "x\n[").TrimEnd());
        Assert.Equal("true", ObsSettingChange.FromKey("obs:Mío|Output|DynamicBitrate", Path.Combine(dir, "basic", "profiles"), null).ReadCurrent());
    }

    [Fact]
    public void Encoders_FromTheNewestLog()
    {
        var logs = Path.Combine(dir, "logs"); Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "2026-01-01 10-00-00.txt"), "10:00:00.000: \t- h264_texture_amf (AMD HW H.264)\n"); File.WriteAllText(Path.Combine(logs, "2026-01-02 10-00-00.txt"), "10:00:00.000: Available Encoders:\n10:00:00.000: \t- obs_nvenc_h264_tex (NVIDIA NVENC H.264)\n10:00:00.000:     obs-x264.dll\n");
        Assert.Equal(new[] { "obs_nvenc_h264_tex" }, ObsLogs.Encoders(logs)); Assert.Empty(ObsLogs.Encoders(null));
    }

    [Fact]
    public async Task Page_AsksToCloseObs()
    {
        var ctx = new CliContext { Catalog = new Catalog(), Registry = new FakeRegistry(), Engine = engine, ObsSettings = Obs(), ObsRunning = () => open };
        var vm = new StreamingViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), new OperationRunner(), _ => true, () => { });
        vm.OnShown(); await vm.Current;
        async Task Click() { vm.Rows.Single(r => r.Id == "obs-bitrate").Actions.Single().Command.Execute(null); await vm.Current; }
        open = true; await Click(); Assert.Equal("Obs.Close", vm.Message); Assert.Equal(Original, File.ReadAllText(Ini));
        open = false; await Click(); Assert.Equal("Obs.Done", vm.Message); await Click(); Assert.Equal(Original, File.ReadAllText(Ini));
        File.Delete(Path.Combine(dir, "user.ini")); vm.Actions.Last().Command.Execute(null); await vm.Current; Assert.DoesNotContain(vm.Rows, r => r.Id == "obs-bitrate");
    }
}
