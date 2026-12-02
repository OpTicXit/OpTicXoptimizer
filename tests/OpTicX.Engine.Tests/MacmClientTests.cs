using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class MacmClientTests
    {
        readonly List<string> _log = new List<string>();

        MacmClient Client(FakeMacmView v, Action<int> sleep = null) => new MacmClient(() => v, _log.Add, sleep ?? (_ => { }));
        static Dictionary<string, int> Vals(string k, int v) => new Dictionary<string, int> { { k, v } };
        static readonly int CoreBoostCur = 47;

        [Fact]
        public void Read_parses_header_and_controls()
        {
            var v = FakeMacmView.Valid();
            var s = Client(v).Read();
            Assert.Equal(MacmState.Ready, s.State);
            Assert.Equal(0x00020003, s.Version);
            var g = Assert.Single(s.Gpus);
            Assert.Equal("VEN_10DE&DEV_25A2", g.GpuId);
            Assert.True(g.CoreBoost.Available);
            Assert.Equal(-200000, g.CoreBoost.Min);
            Assert.Equal(300000, g.CoreBoost.Max);
            Assert.Equal(0, g.CoreBoost.Default);
            Assert.True(g.MemoryBoost.Available && g.PowerLimit.Available && g.ThermalLimit.Available);
            Assert.False(g.CoreClock.Available);
            Assert.True(v.Disposed);
        }

        [Fact]
        public void Gpu_id_falls_back_when_entry_has_no_id_field()
        {
            var v = FakeMacmView.Valid();
            v.SetHeader(16, 236); // GpuEntrySize
            Assert.Equal("GPU0", Client(v).Read().Gpus[0].GpuId);
        }

        [Fact]
        public void Missing_memory_is_not_running()
        {
            var s = new MacmClient(() => null, _log.Add).Read();
            Assert.Equal(MacmState.NotRunning, s.State);
        }

        [Theory]
        [InlineData(0, 0)]                 // signature 0
        [InlineData(0, 0xDEAD)]            // being torn down
        [InlineData(4, 0x00010000)]        // version 1.0
        [InlineData(4, 0x00030000)]        // version 3.0
        [InlineData(8, 20)]                // HeaderSize too small
        [InlineData(16, 100)]              // GpuEntrySize too small
        [InlineData(12, 0)]                // no entries
        [InlineData(12, 17)]               // too many entries
        [InlineData(16, int.MaxValue)]     // overflowing size
        [InlineData(12, -1)]
        public void Bad_signature_version_or_sizes_are_incompatible(int offset, int value)
        {
            var v = FakeMacmView.Valid();
            v.SetHeader(offset, value);
            Assert.Equal(MacmState.Incompatible, Client(v).Read().State);
        }

        [Fact]
        public void Short_block_is_incompatible()
        {
            Assert.Equal(MacmState.Incompatible, Client(new FakeMacmView(20)).Read().State);
            var v = FakeMacmView.Valid();
            Array.Resize(ref v.Data, v.Data.Length - 1); // last entry no longer fits
            Assert.Equal(MacmState.Incompatible, Client(v).Read().State);
        }

        [Fact]
        public void Minor_version_zero_or_above_is_accepted()
        {
            Assert.Equal(MacmState.Ready, Client(FakeMacmView.Valid(0x00020000)).Read().State);
            Assert.Equal(MacmState.Ready, Client(FakeMacmView.Valid(0x00020009)).Read().State);
        }

        [Fact]
        public void Thermal_limit_unavailable_before_v2_1()
        {
            var g = Client(FakeMacmView.Valid(0x00020000)).Read().Gpus[0];
            Assert.False(g.ThermalLimit.Available);
            Assert.True(g.PowerLimit.Available);
            Assert.True(Client(FakeMacmView.Valid(0x00020001)).Read().Gpus[0].ThermalLimit.Available);
        }

        [Fact]
        public void Second_entry_is_read_from_its_own_offset()
        {
            var v = FakeMacmView.Valid(entries: 2);
            v.SetEntry(1, CoreBoostCur, 5000);
            var s = Client(v).Read();
            Assert.Equal(2, s.Gpus.Count);
            Assert.Equal(5000, s.Gpus[1].CoreBoost.Value);
            Assert.Equal(0, s.Gpus[0].CoreBoost.Value);
        }

        [Fact]
        public void Apply_writes_only_requested_cur_fields_and_flush()
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            var waits = 0;
            var commandBeforeWait = -1;
            var c = Client(v, ms =>
            {
                Assert.Equal(100, ms);
                if (++waits == 1) commandBeforeWait = v.ReadInt32(32);
                if (waits == 2) v.WriteInt32(32, 0); // Afterburner takes the command
            });

            var r = c.Apply(0, new Dictionary<string, int> { { "CoreBoost", 15000 }, { "PowerLimit", 110 } }, TimeSpan.FromSeconds(5));

            Assert.Equal(MacmApplyResult.Applied, r);
            Assert.Equal(2, waits);
            Assert.Equal(0x00AB0001, commandBeforeWait);
            var changed = new List<int>();
            for (var o = 0; o < before.Length; o += 4)
                if (BitConverter.ToInt32(before, o) != v.ReadInt32(o)) changed.Add(o);
            Assert.Equal(new[] { 36 + 4 * 43, 36 + 4 * 47 }, changed.ToArray());
            Assert.Equal(15000, v.GetEntry(0, 47));
            Assert.Equal(110, v.GetEntry(0, 43));
            Assert.Equal(0, v.ReadInt32(32));
            Assert.True(v.Disposed);
            Assert.Contains(_log, l => l.Contains("VEN_10DE&DEV_25A2") && l.Contains("CoreBoost 0 -> 15000") && l.Contains("PowerLimit 100 -> 110") && l.Contains("Applied"));
        }

        [Theory]
        [InlineData("CoreBoost", 300001)]
        [InlineData("CoreBoost", -200001)]
        [InlineData("PowerLimit", 49)]
        [InlineData("CoreClock", 1)]       // available bit not set
        [InlineData("Nope", 1)]            // unknown key
        public void Apply_out_of_range_or_unavailable_writes_nothing(string key, int value)
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            var r = Client(v).Apply(0, Vals(key, value), TimeSpan.FromSeconds(1));
            Assert.True(r == MacmApplyResult.OutOfRange || r == MacmApplyResult.NotAvailable);
            Assert.Equal(before, v.Data);
            Assert.Single(_log);
        }

        [Fact]
        public void Apply_with_one_bad_key_writes_none_of_them()
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            var r = Client(v).Apply(0, new Dictionary<string, int> { { "CoreBoost", 15000 }, { "PowerLimit", 500 } }, TimeSpan.FromSeconds(1));
            Assert.Equal(MacmApplyResult.OutOfRange, r);
            Assert.Equal(before, v.Data);
        }

        [Fact]
        public void Apply_thermal_limit_on_v2_0_is_not_available()
        {
            var v = FakeMacmView.Valid(0x00020000);
            var before = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.NotAvailable, Client(v).Apply(0, Vals("ThermalLimit", 80), TimeSpan.FromSeconds(1)));
            Assert.Equal(before, v.Data);
        }

        [Fact]
        public void Apply_unknown_gpu_or_incompatible_or_missing_memory_writes_nothing()
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.NotAvailable, Client(v).Apply(1, Vals("CoreBoost", 1), TimeSpan.FromSeconds(1)));
            Assert.Equal(MacmApplyResult.NotAvailable, Client(v).Apply(-1, Vals("CoreBoost", 1), TimeSpan.FromSeconds(1)));
            v.SetHeader(0, 0);
            var bad = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.Incompatible, Client(v).Apply(0, Vals("CoreBoost", 1), TimeSpan.FromSeconds(1)));
            Assert.Equal(bad, v.Data);
            Assert.Equal(MacmApplyResult.Incompatible, new MacmClient(() => null, _log.Add).Apply(0, Vals("CoreBoost", 1), TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Apply_busy_when_command_pending()
        {
            var v = FakeMacmView.Valid();
            v.SetHeader(32, 0x00AB0001);
            var before = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.Busy, Client(v).Apply(0, Vals("CoreBoost", 15000), TimeSpan.FromSeconds(1)));
            Assert.Equal(before, v.Data);
        }

        [Fact]
        public void Apply_memory_boost_and_thermal_write_their_own_fields()
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            var c = Client(v, ms => v.WriteInt32(32, 0));
            Assert.Equal(MacmApplyResult.Applied, c.Apply(0, new Dictionary<string, int> { { "MemoryBoost", 50000 }, { "ThermalLimit", 80 } }, TimeSpan.FromSeconds(1)));
            var changed = new List<int>();
            for (var o = 0; o < before.Length; o += 4)
                if (BitConverter.ToInt32(before, o) != v.ReadInt32(o)) changed.Add(o);
            Assert.Equal(new[] { 36 + 4 * 51, 36 + 4 * 55 }, changed.ToArray());
        }

        [Theory]
        [InlineData("CoreClock", 0x800 | 0x1)]
        [InlineData("MemoryClock", 0x1000 | 0x4)]
        public void Apply_plain_clock_not_available_when_boost_exists(string key, int flags)
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, 0, flags);
            v.SetEntry(0, 2, 0); v.SetEntry(0, 3, 1000000); // CoreClock min/max
            v.SetEntry(0, 10, 0); v.SetEntry(0, 11, 1000000); // MemoryClock min/max
            var before = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.NotAvailable, Client(v).Apply(0, Vals(key, 5), TimeSpan.FromSeconds(1)));
            Assert.Equal(before, v.Data);
        }

        [Fact]
        public void Read_plain_clocks_come_from_fields_1_and_9()
        {
            var g = Client(FakeMacmView.PlainClocks()).Read().Gpus[0];
            Assert.True(g.CoreClock.Available && g.MemoryClock.Available);
            Assert.False(g.CoreBoost.Available || g.MemoryBoost.Available);
            Assert.Equal(new[] { 1500000, 300000, 2000000, 1400000 }, new[] { g.CoreClock.Value, g.CoreClock.Min, g.CoreClock.Max, g.CoreClock.Default });
            Assert.Equal(new[] { 7000000, 400000, 8000000, 6800000 }, new[] { g.MemoryClock.Value, g.MemoryClock.Min, g.MemoryClock.Max, g.MemoryClock.Default });
        }

        [Fact]
        public void Apply_plain_clocks_write_fields_1_and_9()
        {
            var v = FakeMacmView.PlainClocks();
            var before = (byte[])v.Data.Clone();
            var r = Client(v, ms => v.WriteInt32(32, 0)).Apply(0, new Dictionary<string, int> { { "CoreClock", 1515000 }, { "MemoryClock", 7050000 } }, TimeSpan.FromSeconds(1));
            Assert.Equal(MacmApplyResult.Applied, r);
            var changed = new List<int>();
            for (var o = 0; o < before.Length; o += 4)
                if (BitConverter.ToInt32(before, o) != v.ReadInt32(o)) changed.Add(o);
            Assert.Equal(new[] { 36 + 4 * 1, 36 + 4 * 9 }, changed.ToArray());
            Assert.Equal(0, v.ReadInt32(32)); // Command back to its original 0
        }

        [Fact]
        public void Apply_timeout_when_afterburner_takes_flush_during_rollback_says_so()
        {
            var v = FakeMacmView.Valid();
            // Afterburner flushes right after the rollback write (the only write of 0 to the CoreBoost Cur).
            v.AfterWrite = (o, val) => { if (o == 36 + 4 * 47 && val == 0) v.SetHeader(32, 0); };
            var r = Client(v).Apply(0, Vals("CoreBoost", 15000), TimeSpan.FromMilliseconds(200));
            Assert.Equal(MacmApplyResult.Timeout, r);
            Assert.Contains(_log, l => l.Contains("applied the change before the rollback"));
            // The old values are flushed again so Afterburner actually applies them.
            Assert.Equal(0, v.GetEntry(0, 47));
            Assert.Equal(MacmLayout.FlushCommand, v.ReadInt32(32));
            Assert.Contains(_log, l => l.Contains("flushed again"));
        }

        [Fact]
        public void Apply_refuses_when_the_entry_at_the_index_is_another_gpu()
        {
            var v = FakeMacmView.Valid();
            var before = (byte[])v.Data.Clone();
            Assert.Equal(MacmApplyResult.GpuChanged, Client(v).Apply(0, Vals("CoreBoost", 15000), TimeSpan.FromSeconds(1), "VEN_10DE&DEV_2582"));
            Assert.Equal(before, v.Data);
            Assert.Contains(_log, l => l.Contains("GpuChanged"));
            Assert.Equal(MacmApplyResult.Applied, Client(v, ms => v.WriteInt32(32, 0)).Apply(0, Vals("CoreBoost", 15000), TimeSpan.FromSeconds(1), "VEN_10DE&DEV_25A2"));
        }

        [Fact]
        public void Open_failure_is_incompatible_with_a_reason()
        {
            var c = new MacmClient(() => throw new UnauthorizedAccessException("access denied"), _log.Add);
            var s = c.Read();
            Assert.Equal(MacmState.Incompatible, s.State);
            Assert.Contains("access denied", s.Reason);
            Assert.Equal(MacmApplyResult.Incompatible, c.Apply(0, Vals("CoreBoost", 1), TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Apply_timeout_when_afterburner_never_clears_command()
        {
            var v = FakeMacmView.Valid();
            var waits = 0;
            var r = Client(v, ms => waits++).Apply(0, Vals("CoreBoost", 15000), TimeSpan.FromMilliseconds(300));
            Assert.Equal(MacmApplyResult.Timeout, r);
            Assert.Equal(3, waits);
            Assert.Equal(0, v.GetEntry(0, 47)); // old Cur put back
            Assert.Equal(0x00AB0001, v.ReadInt32(32)); // flush still pending
            Assert.Contains(_log, l => l.Contains("Timeout") && l.Contains("written back"));
        }

        [Fact]
        public void Probe_args_are_accepted()
        {
            Assert.True(Cli.ValidateArgs(new[] { "--macm-probe" }));
            Assert.True(Cli.ValidateArgs(new[] { "--macm-probe", "--write" }));
            Assert.True(Cli.ValidateArgs(new[] { "--catalog", "x", "--macm-probe", "--write" }));
            Assert.False(Cli.ValidateArgs(new[] { "--macm-probe", "--bogus" }));
            Assert.False(Cli.ValidateArgs(new[] { "--macm-probe", "--write", "x" }));
            Assert.True(Cli.IsMacmProbe(new[] { "--macm-probe" }));
            Assert.False(Cli.IsMacmProbe(new[] { "--detect" }));
        }

        [Fact]
        public void Probe_exit_codes()
        {
            var o = new StringWriter();
            Assert.Equal(2, Cli.MacmProbe(new MacmClient(() => null, _log.Add), false, o));

            var v = FakeMacmView.Valid();
            Assert.Equal(0, Cli.MacmProbe(Client(v), false, o));
            Assert.Contains("CoreBoost value 0 min -200000 max 300000 def 0 available True", o.ToString());

            // Fake Afterburner: clears the command at the first wait.
            Assert.Equal(0, Cli.MacmProbe(Client(v, ms => v.WriteInt32(32, 0)), true, o));
            Assert.Equal(0, v.GetEntry(0, 47)); // restored

            var noBoost = FakeMacmView.Valid();
            noBoost.SetEntry(0, 0, 0x400);
            Assert.Equal(3, Cli.MacmProbe(Client(noBoost), true, o));

            // Afterburner never answers: write fails.
            Assert.Equal(3, Cli.MacmProbe(Client(FakeMacmView.Valid(), ms => { }), true, o));
        }
    }
}
