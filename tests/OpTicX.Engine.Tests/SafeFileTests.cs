using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Install;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tools;
using OpTicX.Engine.Wallpaper;
using Xunit;

public class SafeFileTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-safe-" + Guid.NewGuid().ToString("N"));
    public SafeFileTests() { Directory.CreateDirectory(dir); }
    public void Dispose() { try { Directory.Delete(dir, true); } catch { } }
    string At(string name) => Path.Combine(dir, name);

    [Fact]
    public void Writes_the_same_bytes_as_before()
    {
        var lines = new[] { "theme=neon", "", "ñ → 漢" };
        File.WriteAllLines(At("a"), lines); SafeFile.WriteLines(At("b"), lines);
        Assert.Equal(File.ReadAllBytes(At("a")), File.ReadAllBytes(At("b")));
        File.WriteAllText(At("a"), "español"); SafeFile.WriteText(At("b"), "español"); // over a longer one
        Assert.Equal(File.ReadAllBytes(At("a")), File.ReadAllBytes(At("b")));
    }

    [Fact]
    public void A_cut_while_writing_leaves_the_old_one_and_the_next_save_works()
    {
        var f = At("app.txt"); SafeFile.WriteText(f, "old");
        string during = null;
        SafeFile.Write(f, s => { s.WriteByte((byte)'n'); s.Flush(); during = File.ReadAllText(f); }); // what the disk has halfway
        Assert.Equal("old", during); Assert.Equal("n", File.ReadAllText(f));

        File.WriteAllText(f + ".tmp", "hal"); // what a cut leaves behind
        Assert.Equal("n", File.ReadAllText(f));
        SafeFile.WriteText(f, "new");
        Assert.Equal("new", File.ReadAllText(f)); Assert.Equal(new[] { f }, Directory.GetFiles(dir));
    }

    [Fact]
    public void When_it_cannot_be_saved_the_old_one_stays_whole()
    {
        var f = At("app.txt"); SafeFile.WriteText(f, "old");
        Assert.Throws<InvalidOperationException>(() => SafeFile.Write(f, s => { s.WriteByte(1); throw new InvalidOperationException(); }));
        using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var e = Record.Exception(() => SafeFile.WriteText(f, "new"));
            Assert.True(e is IOException || e is UnauthorizedAccessException, e?.ToString()); // what every caller expects
        }
        Assert.Equal("old", File.ReadAllText(f)); Assert.Equal(new[] { f }, Directory.GetFiles(dir));
    }

    [Fact]
    public void A_link_in_place_of_the_temporary_file_is_not_followed()
    {
        var other = At("other.txt"); File.WriteAllText(other, "someone else's");
        var f = At("app.txt");
        Assert.Equal(0, new ProcessRunner().Run("cmd.exe", "/c mklink /H \"" + f + ".tmp\" \"" + other + "\"").ExitCode);
        SafeFile.WriteText(f, "new");
        Assert.Equal("someone else's", File.ReadAllText(other)); Assert.Equal("new", File.ReadAllText(f));
    }

    public static IEnumerable<object[]> Stores => new[] { "options", "language", "wallpaper", "presets", "fan", "originals", "analysis", "fps", "marker" }.Select(n => new object[] { n });

    // Whoever had the file open keeps seeing all of the old one: it was replaced, never written over.
    [Theory]
    [MemberData(nameof(Stores))]
    public void What_the_app_remembers_is_never_written_over(string what)
    {
        var f = At("f"); Action<int> save;
        switch (what)
        {
            case "options": save = i => new AppOptions(f) { Theme = i == 0 ? "light" : "neon" }.ToString(); break;
            case "language": save = i => new Localizer(f, new CultureInfo(i == 0 ? "de-DE" : "es-ES")).Language = i == 0 ? "fr" : "pt"; break;
            case "wallpaper": f = At("settings.txt"); save = i => new WallpaperStore(null, null, dir, null).KeepCustom = i == 0; break;
            case "presets": save = i => new GpuPresets(f, null, null).Save(new GpuPreset { GpuId = "g", Name = "p" + i, Values = new Dictionary<string, int> { ["CoreBoost"] = i } }); break;
            case "fan": save = i => { var c = new GpuFanCurve(null, _ => null, f, null, null); c.SetPoints(GpuFanCurve.Factory.Select(p => new FanPoint(p.Temp + i, p.Percent))); c.Tick(); }; break;
            case "originals": save = i => new BackupStore(f, At("u")).Set(Scope.Machine, new[] { new KeyValuePair<string, string>("k", i.ToString()) }); break;
            case "analysis": save = i => new AnalysisStore(f).Save(new PcAnalysis()); break;
            case "fps": save = i => new FrameMeter { FilePath = f }.Save(new FrameTest { Game = "game" + i }); break;
            default: save = i => ProfileReapply.MarkDone(f, new Version(0, 9, i)); break;
        }
        save(0);
        var old = File.ReadAllText(f); Assert.NotEqual("", old);
        using (var before = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
        {
            save(1);
            Assert.Equal(old, before.ReadToEnd());
        }
        if (what != "analysis") Assert.NotEqual(old, File.ReadAllText(f));
        Assert.False(File.Exists(f + ".tmp"));
    }

    [Fact]
    public void Dragging_the_fan_curve_does_not_write_to_the_disk_for_every_pixel()
    {
        var f = At("fan.txt"); var c = new GpuFanCurve(new MacmClient(() => null, null, _ => { }), _ => null, f, null, null);
        FanPoint[] P(int first) => GpuFanCurve.Factory.Select((p, i) => i == 0 ? new FanPoint(first, p.Percent) : p).ToArray();
        for (var t = 25; t < 50; t++) c.SetPoints(P(t));
        Assert.False(File.Exists(f));
        c.Tick();
        Assert.Equal(49, new GpuFanCurve(null, _ => null, f, null, null).Points[0].Temp);
        c.SetPoints(P(30)); c.Pause(); // OpTicX closes right after
        Assert.Equal(30, new GpuFanCurve(null, _ => null, f, null, null).Points[0].Temp);
    }
}
