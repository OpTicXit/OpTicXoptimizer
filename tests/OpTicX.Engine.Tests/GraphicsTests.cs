using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class FakeNvidia : INvidiaDriver
    {
        public Dictionary<uint, uint> Set_ = new Dictionary<uint, uint>();
        public bool Available { get; set; } = true;
        public uint? Get(uint id) => Set_.TryGetValue(id, out var v) ? v : (uint?)null;
        public void Set(uint id, uint? value) { if (value == null) Set_.Remove(id); else Set_[id] = value.Value; }
    }

    public class GraphicsTests : IDisposable
    {
        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-gfx-" + Guid.NewGuid().ToString("N"));
        public GraphicsTests() { Directory.CreateDirectory(dir); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

        static TweakDefinition Nv(string name, string applied) => new TweakDefinition { Changes = new List<ChangeSpec> { new ChangeSpec { NvidiaSetting = new NvidiaSettingSpec { Name = name, Applied = applied } } } };

        [Fact] public void Nvidia_setting_goes_to_the_driver_and_back_to_what_was_there()
        {
            var nv = new FakeNvidia(); nv.Set_[0x1057EB71] = 5;
            var c = new ChangeFactory(new FakeRegistry(), null, null) { Nvidia = nv }.Create(Nv("PREFERRED_PSTATE", "1")).Single();
            Assert.Equal("5", c.ReadCurrent()); c.Write("1"); Assert.Equal(1u, nv.Set_[0x1057EB71]);
            c.Write("5"); Assert.Equal(5u, nv.Set_[0x1057EB71]); c.Write(Values.Absent); Assert.Equal(Values.Absent, c.ReadCurrent());
            nv.Available = false; Assert.False(c.TargetExists());
            Assert.False(new ChangeFactory(new FakeRegistry(), null, null).Create(Nv("PREFERRED_PSTATE", "1")).Single().TargetExists()); // no driver given: never the real one
        }

        [Theory, InlineData(144, "141"), InlineData(60, "57"), InlineData(0, null)]
        public void Fps_cap_follows_the_screen(int hz, string expected) =>
            Assert.Equal(expected, new ChangeFactory(new FakeRegistry(), null, null) { Nvidia = new FakeNvidia(), DisplayHz = () => hz }.Create(Nv("FRL_FPS", "display-hz-3")).SingleOrDefault()?.AppliedValue);

        [Theory]
        [InlineData("{\r\n  \"a\": \"\u00f1\",\r\n  \"enableHardwareAcceleration\": true,\r\n  \"b\": {}\r\n}", "{\r\n  \"a\": \"\u00f1\",\r\n  \"enableHardwareAcceleration\": false,\r\n  \"b\": {}\r\n}")]
        [InlineData("{\"a\": 1}", "{\"enableHardwareAcceleration\": false,\"a\": 1}")]
        [InlineData("{}", "{\"enableHardwareAcceleration\": false}")]
        public void Discord_changes_one_word_and_keeps_the_rest(string before, string after)
        {
            var f = Path.Combine(dir, "settings.json"); File.WriteAllText(f, before); var open = true;
            var c = new DiscordSettingChange(f, () => open);
            Assert.Throws<InvalidOperationException>(() => c.Write("false")); Assert.Equal(before, File.ReadAllText(f));
            open = false; var was = c.ReadCurrent(); c.Write("false");
            Assert.Equal(after, File.ReadAllText(f)); Assert.Equal("false", c.ReadCurrent()); Assert.Equal(before, File.ReadAllText(f + ".opticx.bak"));
            c.Write(was); Assert.NotEqual("false", c.ReadCurrent()); Assert.Single(Directory.GetFiles(dir, "*.json"));
        }

        // Read only, by hand: set OPTICX_GPU_OUT to a file. The write is rehearsed in a session that is never saved.
        [Fact] public void Real_cards_and_driver()
        {
            var f = Environment.GetEnvironmentVariable("OPTICX_GPU_OUT"); if (f == null || Environment.GetEnvironmentVariable("OPTICX_GPU_TEST") != null) return;
            var o = OpTicX.Engine.Hardware.GpuCards.Read(new WindowsRegistry()).Select(g => g.Name + " | " + g.Vendor + " | integrated " + g.Integrated + " | " + (g.MemoryBytes >> 20) + " MB | " + g.Driver).ToList();
            var nv = new NvidiaDriver(); o.Add("nvidia " + nv.Available);
            if (nv.Available) foreach (var id in NvidiaSettingChange.Ids)
                { var was = nv.Get(id.Value); o.Add(id.Key + " = " + was + " | rehearsed 1 -> " + nv.Rehearse(id.Value, 1) + " | reset -> " + nv.Rehearse(id.Value, null) + " | after " + nv.Get(id.Value)); }
            File.WriteAllLines(f, o);
        }
    }
}
