using System;
using System.IO;
using System.Runtime.InteropServices;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    /// <summary>A graphics card whose power limit lives in memory, with a range like a real card's.</summary>
    public class FakeGpuPower : IGpuPower
    {
        public bool Available { get; set; } = true;
        public string Vendor { get; set; } = "nvidia";
        public int Min = 50, Max = 120, Default = 100, Current = 100;
        public string Name = "NVIDIA GeForce RTX 4070";
        public bool Refuses;
        public GpuPowerRange Read() => Available ? new GpuPowerRange { Name = Name, Min = Min, Max = Max, Default = Default, Current = Current } : null;
        public void Set(int percent) { if (!Refuses) Current = Math.Max(Min, Math.Min(Max, percent)); }
    }

    /// <summary>NVIDIA's library made in memory: whole buffers, laid out as nvapi-rs declares them (NV_GPU_POWER_INFO_V1, NV_GPU_POWER_STATUS_V1).</summary>
    public class FakeNvapi
    {
        delegate int D0(); delegate int D2(IntPtr a, IntPtr b);
        readonly FakeAdlx native = new FakeAdlx(); // for its native jump
        public int[] Info = new int[46], Status = new int[18];
        public int Writes;
        public FakeNvapi()
        {
            Info[0] = 184 | 1 << 16; Info[1] = 1 | 1 << 8;          // valid, one entry
            Info[2 + 3] = 37500; Info[2 + 6] = 100000; Info[2 + 9] = 114000;
            Status[0] = 72 | 1 << 16; Status[1] = 1; Status[2] = 7; Status[3] = 8; Status[4] = 100000; Status[5] = 9;
        }
        int Give(int[] from, IntPtr to) { if (Marshal.ReadInt32(to) != from[0]) return -9; Marshal.Copy(from, 0, to, from.Length); return 0; }
        public IntPtr Query(uint id)
        {
            switch (id)
            {
                case 0x0150E828: return native.Fn(new D0(() => 0));
                case 0xE5AC921F: return native.Fn(new D2((h, n) => { Marshal.WriteIntPtr(h, (IntPtr)77); Marshal.WriteInt32(n, 1); return 0; }));
                case 0x34206D86: return native.Fn(new D2((g, b) => g != (IntPtr)77 ? -1 : Give(Info, b)));
                case 0x70916171: return native.Fn(new D2((g, b) => g != (IntPtr)77 ? -1 : Give(Status, b)));
                case 0xAD95F5ED: return native.Fn(new D2((g, b) => { if (g != (IntPtr)77 || Marshal.ReadInt32(b) != Status[0]) return -1; Marshal.Copy(b, Status, 0, 18); Writes++; return 0; }));
                default: return IntPtr.Zero;
            }
        }
    }

    public class GpuPowerTests
    {
        static string File0() => Path.Combine(Path.GetTempPath(), "opticx-gpu-" + Path.GetRandomFileName(), "gpu-power.txt");

        [Fact]
        public void Nvidia_WritesOnlyThePowerField()
        {
            var lib = new FakeNvapi(); var d = new NvidiaPower(lib.Query);
            Assert.True(d.Available);
            var r = d.Read(); Assert.Equal(new[] { 38, 100, 114, 100 }, new[] { r.Min, r.Default, r.Max, r.Current });
            var want = (int[])lib.Status.Clone(); want[4] = 110000;
            d.Set(110); Assert.Equal(want, lib.Status); Assert.Equal(110, d.Read().Current);
            d.Set(500); Assert.Equal(114000, lib.Status[4]);
            d.Set(0); Assert.Equal(38000, lib.Status[4]);
        }

        [Fact]
        public void Nvidia_LayoutThatDoesNotFit_IsNeverWritten()
        {
            foreach (var spoil in new Action<FakeNvapi>[] { l => l.Info[2 + 6] = 0, l => l.Info[2 + 9] = 90000, l => l.Info[1] = 0, l => l.Status[1] = 0, l => l.Status[4] = 0, l => l.Info[0] = 1 })
            {
                var lib = new FakeNvapi(); spoil(lib); var d = new NvidiaPower(lib.Query);
                Assert.False(d.Available); Assert.Throws<InvalidOperationException>(() => d.Set(110)); Assert.Equal(0, lib.Writes);
            }
            Assert.False(new NvidiaPower(_ => IntPtr.Zero).Available);
        }

        [Theory, InlineData(false), InlineData(true)]
        public void Amd_ReachesTheRightCalls_AndGivesEverythingBack(bool old)
        {
            var lib = new FakeAdlx { Old = old }; var d = new RadeonPower(lib.Entry);
            Assert.True(d.Available);
            var r = d.Read(); Assert.Equal("AMD Radeon RX 9070 XT", r.Name); Assert.Equal(new[] { -10, 0, 15, 0 }, new[] { r.Min, r.Default, r.Max, r.Current });
            d.Set(10); Assert.Equal(10, d.Read().Current);
            d.Set(90); Assert.Equal(15, lib.Mem["power"]);
            d.Set(-90); Assert.Equal(-10, lib.Mem["power"]);
            Assert.Empty(lib.Wrong); Assert.Equal(0, lib.Open);
            lib.Missing.Add("ManualPower"); Assert.False(new RadeonPower(lib.Entry).Available); Assert.Equal(0, lib.Open);
        }

        [Fact]
        public void Store_KeepsTheWayBack_WhenTheDriverFails()
        {
            var file = File0(); var drv = new FakeGpuPower(); var store = new GpuTuningStore(drv, file);
            drv.Refuses = true; Assert.Throws<InvalidOperationException>(() => store.Apply(115)); Assert.False(File.Exists(file)); // nothing changed, nothing written down
            drv.Refuses = false; store.Apply(115);
            drv.Refuses = true; Assert.Throws<InvalidOperationException>(() => store.Undo()); Assert.True(File.Exists(file));
            drv.Refuses = false; drv.Available = false; Assert.Throws<InvalidOperationException>(() => store.Undo()); Assert.True(File.Exists(file));
            drv.Available = true; store.Undo(); Assert.Equal(100, drv.Current); Assert.False(File.Exists(file));
        }

        [Fact]
        public void Store_LooksForTheCardOnlyWhenNeeded()
        {
            var looked = 0; var store = new GpuTuningStore(() => { looked++; return new FakeGpuPower(); }, File0());
            store.Undo(); Assert.Equal(0, looked);
            Assert.True(store.Available); Assert.Equal(1, looked);
        }

        [Fact]
        public void Store_Applies_RemembersOriginal_AndRevertsAndForgets()
        {
            var file = File0();
            var drv = new FakeGpuPower();
            var store = new GpuTuningStore(drv, file);
            Assert.True(store.Available);
            Assert.Null(store.Applied);

            store.Apply(115);
            Assert.Equal(115, drv.Current);
            Assert.Equal(115, store.Applied);
            Assert.True(File.Exists(file));

            // A second change keeps the real original (100), not the value in between.
            store.Apply(110);
            Assert.Equal(110, drv.Current);

            var r = store.Read();
            Assert.Equal(110, r.Current);
            Assert.False(store.Changed);

            store.Undo();
            Assert.Equal(100, drv.Current); // back to the value from before OpTicX
            Assert.Null(store.Applied);
            Assert.False(File.Exists(file));
        }

        [Fact]
        public void Apply_ClampsToRange_AndBackToFactoryForgets()
        {
            var file = File0();
            var drv = new FakeGpuPower();
            var store = new GpuTuningStore(drv, file);

            store.Apply(999);                 // above the card's max
            Assert.Equal(120, drv.Current);
            Assert.Equal(120, store.Applied);

            store.Apply(100);                 // the factory value: nothing to remember
            Assert.Equal(100, drv.Current);
            Assert.Null(store.Applied);
            Assert.False(File.Exists(file));
        }

        [Fact]
        public void Read_ReportsChanged_WhenSomethingElseMovedIt()
        {
            var file = File0();
            var drv = new FakeGpuPower();
            var store = new GpuTuningStore(drv, file);
            store.Apply(115);
            drv.Current = 100;                // moved behind OpTicX's back
            store.Read();
            Assert.True(store.Changed);
        }

        [Fact]
        public void Choices_StayInsideRange_AndIncludeFactoryAndEnds()
        {
            var r = new GpuPowerRange { Min = 50, Max = 120, Default = 100, Current = 100 };
            var c = GpuPower.Choices(r, 5);
            Assert.Equal(50, c[0]);
            Assert.Equal(120, c[c.Count - 1]);
            Assert.Contains(100, c);
            Assert.All(c, v => Assert.InRange(v, 50, 120));
        }

        [Fact]
        public void Detect_PrefersNvidia_ThenAmd_ElseNull()
        {
            var nv = new FakeGpuPower { Vendor = "nvidia" };
            var amd = new FakeGpuPower { Vendor = "amd" };
            Assert.Equal("nvidia", GpuPower.Detect(() => nv, () => amd).Vendor);
            nv.Available = false;
            Assert.Equal("amd", GpuPower.Detect(() => nv, () => amd).Vendor);
            amd.Available = false;
            Assert.Null(GpuPower.Detect(() => nv, () => amd));
        }
    }
}
