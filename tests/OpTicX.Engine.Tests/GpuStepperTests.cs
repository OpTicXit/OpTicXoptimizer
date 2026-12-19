using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class GpuStepperTests : IDisposable
    {
        class FakeEvents : IStabilityEvents
        {
            public bool Crash; public DateTime? Asked;
            public bool CrashSince(DateTime utc) { Asked = utc; return Crash; }
        }

        const int CoreBoostCur = 47, MemBoostCur = 51, PowerCur = 43, ThermalCur = 55, CoreClockCur = 1;
        static readonly DateTime T0 = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        DateTime _now = T0;

        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-step-" + Guid.NewGuid().ToString("N"));
        readonly List<string> _log = new List<string>();
        readonly List<string> _ensured = new List<string>();
        readonly FakeEvents _events = new FakeEvents();
        string File_ => Path.Combine(_dir, "overclock-state.yml");

        public GpuStepperTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        // Afterburner acts as soon as the flush command is written.
        GpuStepper Stepper(FakeMacmView v) => Wire(v) ? new GpuStepper(new MacmClient(() => v, _log.Add, _ => { }), _events, File_, _log.Add, () => _now, _ensured.Add) : null;

        // Afterburner that never answers: every Apply times out.
        GpuStepper Deaf(FakeMacmView v) => new GpuStepper(new MacmClient(() => v, _log.Add, _ => { }), _events, File_, _log.Add, () => _now, _ensured.Add);

        static bool Wire(FakeMacmView v)
        {
            v.AfterWrite = (o, val) => { if (o == MacmLayout.OffCommand && val == MacmLayout.FlushCommand) v.SetHeader(MacmLayout.OffCommand, 0); };
            return true;
        }
        static MacmGpu Gpu(FakeMacmView v) => new MacmClient(() => v, null, _ => { }).Read().Gpus[0];

        // Apply one step and report it stable, like the screen would after a good test.
        static MacmApplyResult Step(GpuStepper s, FakeMacmView v, bool laptop = false, bool stable = true)
        {
            var r = s.ApplyNext(Gpu(v), laptop, false, StartupApply.Off);
            if (stable && r == MacmApplyResult.Applied) s.MarkStable(Gpu(v).GpuId);
            return r;
        }

        [Fact]
        public void Desktop_first_step_raises_limits_to_max()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            var p = s.Next(Gpu(v), false, false);
            Assert.Equal(StepKind.Limits, p.Kind);
            Assert.Equal(120, p.Values["PowerLimit"]);
            Assert.False(p.Values.ContainsKey("ThermalLimit")); // the temperature limit is never raised
            Assert.Equal(MacmApplyResult.Applied, s.ApplyNext(Gpu(v), false, false, StartupApply.Off));
            Assert.Equal(120, v.GetEntry(0, PowerCur));
            Assert.Equal(83, v.GetEntry(0, ThermalCur));
            Assert.Equal(StepStatus.Testing, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Theory]
        [InlineData(OpTicX.Engine.Analysis.ThermalState.Hot)]
        [InlineData(OpTicX.Engine.Analysis.ThermalState.NoData)]
        public void Limits_HotOrNotMeasured_StaysAtFactory_UntilTheUserPassesThem(OpTicX.Engine.Analysis.ThermalState gpu)
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v); s.Thermal = () => gpu; s.RefreshLimits();
            var g = Gpu(v);
            Assert.Equal(g.PowerLimit.Default, s.Limit(g, "PowerLimit")); Assert.Equal(g.CoreBoost.Default, s.Limit(g, "CoreBoost"));
            Assert.Null(s.Next(g, false, false)); Assert.True(s.StoppedByLimit(g, false, false));
            s.GoPastLimit(g.GpuId);
            Assert.NotNull(s.Next(g, false, false)); Assert.False(s.StoppedByLimit(g, false, false));
        }

        [Fact]
        public void Limits_NeverPassTheCardRange()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v); s.Thermal = () => OpTicX.Engine.Analysis.ThermalState.Cold; s.RefreshLimits();
            var g = Gpu(v);
            foreach (var k in new[] { "CoreBoost", "MemoryBoost", "PowerLimit", "ThermalLimit" }) Assert.InRange(s.Limit(g, k), g.Control(k).Default, g.Control(k).Max);
            Assert.True(s.Limit(g, "CoreBoost") <= 150000);
        }

        [Fact]
        public void Desktop_skips_limits_when_already_at_max_and_steps_core_by_15000()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            var p = Stepper(v).Next(Gpu(v), false, false);
            Assert.Equal(StepKind.CoreClock, p.Kind);
            Assert.Equal(15000, p.Values["CoreBoost"]);
        }

        [Fact]
        public void Laptop_never_touches_limits_and_steps_core_by_15000()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            var p = s.Next(Gpu(v), true, false);
            Assert.Equal(StepKind.CoreClock, p.Kind);
            Assert.Equal(15000, p.Values["CoreBoost"]); // NVIDIA moves the core in ~15 MHz bins: same step as a desktop
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, laptop: true));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(100, v.GetEntry(0, PowerCur));
            Assert.Equal(83, v.GetEntry(0, ThermalCur));
        }

        [Fact]
        public void Laptop_core_boost_first_then_memory_boost_like_the_rtx_3050_laptop()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, 0, 0x800 | 0x1000);
            v.SetEntry(0, CoreBoostCur + 1, -502296); v.SetEntry(0, CoreBoostCur + 2, 20000);
            v.SetEntry(0, MemBoostCur + 1, -502296); v.SetEntry(0, MemBoostCur + 2, 3000000);
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, true));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            // next core step (30000) would pass Max 20000 -> core done, memory begins
            var p = s.Next(Gpu(v), true, false);
            Assert.Equal(StepKind.MemoryClock, p.Kind);
            Assert.Equal(25000, p.Values["MemoryBoost"]);
            Assert.True(s.State("VEN_10DE&DEV_25A2").CoreDone);
        }

        [Fact]
        public void Gpu_with_nothing_available_has_no_proposal_and_no_crash()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, 0, 0);
            var s = Stepper(v);
            Assert.Null(s.Next(Gpu(v), false, false));
            Assert.Null(s.Next(Gpu(v), true, false));
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyNext(Gpu(v), false, false, StartupApply.Off));
            Assert.Equal(MacmApplyResult.NotAvailable, s.RestoreMine(Gpu(v)));
            Assert.Equal(MacmApplyResult.NotAvailable, s.RestoreFactory(Gpu(v)));
        }

        [Fact]
        public void No_step_on_battery_or_while_testing()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Assert.Null(s.Next(Gpu(v), true, true));
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyNext(Gpu(v), true, true, StartupApply.Off));
            Assert.Equal(0, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, laptop: true, stable: false));
            Assert.Null(s.Next(Gpu(v), true, false));
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyNext(Gpu(v), true, false, StartupApply.Off));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Null(s.Next(Gpu(v), false, false));   // still testing
        }

        [Fact]
        public void Desktop_on_battery_gets_no_step_either()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Assert.Null(s.Next(Gpu(v), false, true));
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyNext(Gpu(v), false, true, StartupApply.Off));
            Assert.Equal(100, v.GetEntry(0, PowerCur));
            Assert.Empty(s.State("VEN_10DE&DEV_25A2").Steps);
        }

        [Fact]
        public void Interrupted_limits_step_is_proposed_again()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, stable: false));   // limits testing
            Assert.Equal(MacmApplyResult.Applied, s.MarkInterrupted(Gpu(v)));
            Assert.Equal(StepKind.Limits, s.Next(Gpu(v), false, false).Kind);
        }

        const string HandState = "- gpu-id: 'VEN_10DE&DEV_25A2'\n  originals:{0}\n  steps:\n  - kind: CoreClock\n    values:\n      CoreBoost: 15000\n    status: Testing\n    applied-utc: 2026-12-01T10:00:00Z\n";

        [Fact]
        public void Revert_with_empty_previous_falls_back_to_originals()
        {
            File.WriteAllText(File_, string.Format(HandState, "\n    CoreBoost: 5000"));
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur, 15000);
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.Applied, s.MarkFailed(Gpu(v)));
            Assert.Equal(5000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(StepStatus.Failed, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Revert_with_no_value_to_go_back_to_is_not_available_and_stays_testing()
        {
            File.WriteAllText(File_, string.Format(HandState, ""));
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur, 15000);
            var before = (byte[])v.Data.Clone();
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.NotAvailable, s.MarkFailed(Gpu(v)));
            Assert.Equal(before, v.Data);
            Assert.Equal(StepStatus.Testing, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Step_uses_the_value_afterburner_shows_now_not_a_stale_read()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            v.SetEntry(0, CoreBoostCur, 30000);
            var stale = Gpu(v);
            v.SetEntry(0, CoreBoostCur, 0);                       // the user lowered it in Afterburner
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.Applied, s.ApplyNext(stale, false, false, StartupApply.Off));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(0, s.State("VEN_10DE&DEV_25A2").Steps.Single().Previous["CoreBoost"]);
            Assert.Equal(MacmApplyResult.Applied, s.MarkFailed(stale));
            Assert.Equal(0, v.GetEntry(0, CoreBoostCur));
        }

        [Fact]
        public void Gpu_gone_from_afterburner_writes_nothing()
        {
            var v = FakeMacmView.Valid();
            var old = Gpu(v);
            v.SetAnsi(0, 3500, "VEN_10DE&DEV_9999");
            var before = (byte[])v.Data.Clone();
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.GpuChanged, s.ApplyNext(old, false, false, StartupApply.Off));
            Assert.Equal(MacmApplyResult.GpuChanged, s.RestoreFactory(old));
            Assert.Equal(before, v.Data);
            Assert.Empty(s.State("VEN_10DE&DEV_25A2").Steps);
        }

        [Fact]
        public void Swapped_gpu_order_targets_the_gpu_by_its_id()
        {
            var v = FakeMacmView.Valid(entries: 2);
            v.SetAnsi(1, 3500, "VEN_10DE&DEV_2582");
            var second = new MacmClient(() => v, null, _ => { }).Read().Gpus[1];
            v.SetAnsi(0, 3500, "VEN_10DE&DEV_2582");             // Afterburner lists them the other way round now
            v.SetAnsi(1, 3500, "VEN_10DE&DEV_25A2");
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.Applied, s.ApplyNext(second, true, false, StartupApply.Off));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(0, v.GetEntry(1, CoreBoostCur));
        }

        [Fact]
        public void Save_replaces_a_leftover_temp_file_and_round_trips()
        {
            File.WriteAllText(File_ + ".tmp", "junk from an interrupted save");
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v);                                           // the first save creates the file, the second replaces it
            Assert.False(File.Exists(File_ + ".tmp"));
            Assert.Equal(new[] { File_ }, Directory.GetFiles(_dir));
            Assert.Equal(StepStatus.Stable, Stepper(v).State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Testing_step_whose_values_are_gone_after_a_restart_is_interrupted_without_writing()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            var s = Stepper(v);
            Step(s, v, stable: false);                            // core 15000 testing
            Assert.Empty(s.CheckReset(new[] { Gpu(v) }));         // still set: left alone
            v.SetEntry(0, CoreBoostCur, 0);                       // Afterburner back at factory after a reboot
            var writes = 0;
            v.AfterWrite = (o, val) => writes++;
            Assert.Equal(new[] { "VEN_10DE&DEV_25A2" }, s.CheckReset(new[] { Gpu(v) }).ToArray());
            Assert.Equal(0, writes);
            var st = Stepper(v).State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Interrupted, st.Steps.Single().Status);
            Assert.False(st.CoreDone);
        }

        [Fact]
        public void Unplug_mid_test_marks_interrupted_and_restores_without_done()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true);                                   // 15000 stable
            Step(s, v, true, stable: false);                    // 30000 testing
            Assert.Equal(30000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, s.MarkInterrupted(Gpu(v)));
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Interrupted, st.Steps.Last().Status);
            Assert.False(st.CoreDone);
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(30000, s.Next(Gpu(v), true, false).Values["CoreBoost"]);
        }

        [Fact]
        public void Startup_on_blocks_steps()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyNext(Gpu(v), false, false, StartupApply.On));
            Assert.Equal(100, v.GetEntry(0, PowerCur));
            Assert.Contains(_log, l => l.Contains("desactiva aplicar al iniciar en Afterburner"));
            Assert.Empty(s.State("VEN_10DE&DEV_25A2").Steps);
        }

        [Fact]
        public void Originals_saved_once_and_restore_mine_uses_them()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur, 5000);
            var s = Stepper(v);
            Step(s, v); Step(s, v);                              // limits, core
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Equal(5000, st.Originals["CoreBoost"]);
            Assert.Equal(100, st.Originals["PowerLimit"]);
            Assert.Equal(83, st.Originals["ThermalLimit"]);
            Assert.Equal(20000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, s.RestoreMine(Gpu(v)));
            Assert.Equal(5000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(100, v.GetEntry(0, PowerCur));
            Assert.Equal(2, st.Steps.Count);                     // history kept
            Assert.Equal(5000, s.State("VEN_10DE&DEV_25A2").Originals["CoreBoost"]);
        }

        [Fact]
        public void Restore_factory_applies_defaults_and_ends_a_running_test()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur + 3, 1000);               // Def of CoreBoost
            var s = Stepper(v);
            Step(s, v, stable: false);                           // limits testing
            Assert.Equal(MacmApplyResult.Applied, s.RestoreFactory(Gpu(v)));
            Assert.Equal(1000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(100, v.GetEntry(0, PowerCur));
            Assert.Equal(StepStatus.Interrupted, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Failed_step_reverts_to_last_stable_and_stops_that_setting()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v);                                          // limits stable
            Step(s, v);                                          // core 15000 stable
            Step(s, v, stable: false);                           // core 30000 testing
            Assert.Equal(30000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, s.MarkFailed(Gpu(v)));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(120, v.GetEntry(0, PowerCur));          // limits untouched by the revert
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Failed, st.Steps.Last().Status);
            Assert.True(st.CoreDone);
            Assert.Equal(StepKind.MemoryClock, s.Next(Gpu(v), false, false).Kind);
        }

        [Fact]
        public void Failed_first_step_reverts_to_originals()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur, 5000);
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            var s = Stepper(v);
            Step(s, v, stable: false);
            Assert.Equal(20000, v.GetEntry(0, CoreBoostCur));
            s.MarkFailed(Gpu(v));
            Assert.Equal(5000, v.GetEntry(0, CoreBoostCur));
        }

        [Fact]
        public void Crash_since_step_marks_failed_on_open()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true, stable: false);
            v.SetEntry(0, CoreBoostCur, 15000);                  // still applied
            _events.Crash = true;
            _now = T0.AddHours(3);                               // clock moved on: CrashSince must get the step's AppliedUtc
            var again = Stepper(v);                              // new session
            var found = again.CheckCrashes(new[] { Gpu(v) });
            Assert.Equal(new[] { new KeyValuePair<string, MacmApplyResult>("VEN_10DE&DEV_25A2", MacmApplyResult.Applied) }, found);
            Assert.Equal(T0, _events.Asked);
            var st = again.State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Failed, st.Steps.Single().Status);
            Assert.True(st.CoreDone);
            Assert.Equal(0, v.GetEntry(0, CoreBoostCur));
            Assert.Contains(_log, l => l.Contains("crash"));
        }

        [Fact]
        public void Apply_not_applied_records_no_step()
        {
            var v = FakeMacmView.Valid();
            var s = Deaf(v);                                      // no Wire: flush never clears
            Assert.Equal(MacmApplyResult.Timeout, s.ApplyNext(Gpu(v), true, false, StartupApply.Off));
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Empty(st.Steps);
            Assert.Equal(0, st.Originals["CoreBoost"]);
            Assert.NotNull(s.Next(Gpu(v), true, false));
            Assert.DoesNotContain("Testing", File.ReadAllText(File_));

            var busy = FakeMacmView.Valid();
            busy.SetHeader(MacmLayout.OffCommand, 1);
            File.Delete(File_);
            var s2 = Deaf(busy);
            Assert.Equal(MacmApplyResult.Busy, s2.ApplyNext(Gpu(busy), true, false, StartupApply.Off));
            Assert.Empty(s2.State("VEN_10DE&DEV_25A2").Steps);
            Assert.NotNull(s2.Next(Gpu(busy), true, false));
            Assert.DoesNotContain("Testing", File.ReadAllText(File_));
        }

        [Fact]
        public void Revert_that_does_not_apply_leaves_step_testing()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true, stable: false);
            v.AfterWrite = null;                                  // Afterburner stops answering
            Assert.Equal(MacmApplyResult.Timeout, s.MarkFailed(Gpu(v)));
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Testing, st.Steps.Single().Status);
            Assert.False(st.CoreDone);
            Assert.NotEqual(MacmApplyResult.Applied, s.MarkInterrupted(Gpu(v)));   // flush left pending: Busy now
            Assert.NotEqual(MacmApplyResult.Applied, s.RestoreMine(Gpu(v)));
            Assert.Equal(StepStatus.Testing, st.Steps.Single().Status);
            Assert.Null(s.Next(Gpu(v), true, false));             // still blocked, nothing stacked on top
            Wire(v);
            v.SetHeader(MacmLayout.OffCommand, 0);
            Assert.Equal(MacmApplyResult.Applied, s.MarkFailed(Gpu(v)));   // retry works
            Assert.Equal(StepStatus.Failed, st.Steps.Single().Status);
            Assert.True(st.CoreDone);
        }

        [Fact]
        public void Revert_goes_to_value_before_the_step_not_to_old_stable_after_restore_mine()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            var s = Stepper(v);
            Step(s, v); Step(s, v);                               // 15000, 30000 stable
            Assert.Equal(30000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, s.RestoreMine(Gpu(v)));
            Assert.Equal(0, v.GetEntry(0, CoreBoostCur));
            Step(s, v, stable: false);                            // 15000 again, testing
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            s.MarkFailed(Gpu(v));
            Assert.Equal(0, v.GetEntry(0, CoreBoostCur));
        }

        [Fact]
        public void Unreadable_state_file_is_backed_up_once()
        {
            File.WriteAllText(File_, "::: not [yaml");
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            s.State("X");
            Assert.Equal("::: not [yaml", File.ReadAllText(File_ + ".bak"));
            Step(s, v);                                           // overwrites the state file
            File.WriteAllText(File_, "also {{ bad");
            Stepper(v).State("X");
            Assert.Equal("::: not [yaml", File.ReadAllText(File_ + ".bak"));   // first copy kept
        }

        [Fact]
        public void Null_dictionaries_in_hand_edited_state_load_as_empty()
        {
            File.WriteAllText(File_, "- gpu-id: G\n  originals:\n  steps:\n  - kind: CoreClock\n    status: Testing\n    values:\n");
            var st = Stepper(FakeMacmView.Valid()).State("G");
            Assert.Empty(st.Originals);
            var step = Assert.Single(st.Steps);
            Assert.Empty(step.Values);
            Assert.Empty(step.Previous);
        }

        [Fact]
        public void No_crash_leaves_testing_step_alone()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true, stable: false);
            Assert.Empty(s.CheckCrashes(new[] { Gpu(v) }));
            Assert.Equal(StepStatus.Testing, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Uses_absolute_clock_when_boost_unavailable()
        {
            var v = FakeMacmView.PlainClocks();
            var s = Stepper(v);
            var p = s.Next(Gpu(v), false, false);
            Assert.Equal(StepKind.CoreClock, p.Kind);
            Assert.Equal(1515000, p.Values["CoreClock"]);
            Assert.Equal(MacmApplyResult.Applied, Step(s, v));
            Assert.Equal(1515000, v.GetEntry(0, CoreClockCur));
            Assert.Equal(1530000, s.Next(Gpu(v), false, false).Values["CoreClock"]);
        }

        [Fact]
        public void Setting_done_when_next_step_exceeds_max()
        {
            var v = FakeMacmView.Valid();
            v.SetEntry(0, CoreBoostCur, 295000);                 // +15000 > Max 300000
            v.SetEntry(0, PowerCur, 120); v.SetEntry(0, ThermalCur, 90);
            var s = Stepper(v);
            var p = s.Next(Gpu(v), false, false);
            Assert.Equal(StepKind.MemoryClock, p.Kind);
            Assert.True(s.State("VEN_10DE&DEV_25A2").CoreDone);
            Assert.False(s.State("VEN_10DE&DEV_25A2").MemoryDone);
        }

        [Fact]
        public void State_survives_reload_from_file()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v); Step(s, v, stable: false);
            var back = Stepper(v).State("VEN_10DE&DEV_25A2");
            Assert.Equal(100, back.Originals["PowerLimit"]);
            Assert.Equal(2, back.Steps.Count);
            Assert.Equal(StepKind.Limits, back.Steps[0].Kind);
            Assert.Equal(StepStatus.Stable, back.Steps[0].Status);
            Assert.Equal(120, back.Steps[0].Values["PowerLimit"]);
            Assert.Equal(StepStatus.Testing, back.Steps[1].Status);
            Assert.Equal(T0, back.Steps[1].AppliedUtc);
            Assert.Equal(DateTimeKind.Utc, back.Steps[1].AppliedUtc.Kind);
            Assert.NotEmpty(_ensured);
        }

        [Fact]
        public void Missing_or_corrupt_state_file_means_empty_state()
        {
            var v = FakeMacmView.Valid();
            Assert.Empty(Stepper(v).State("X").Steps);
            File.WriteAllText(File_, "::: not [yaml");
            Assert.Empty(Stepper(v).State("X").Steps);
            Assert.Contains(_log, l => l.Contains("state file unreadable"));
        }
            [Fact]
        public void CheckCrashes_reports_a_failed_revert_and_leaves_the_step_testing()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true, stable: false);
            _events.Crash = true;
            v.AfterWrite = null; // Afterburner stops answering
            var found = s.CheckCrashes(new[] { Gpu(v) });
            Assert.Equal(MacmApplyResult.Timeout, Assert.Single(found).Value);
            Assert.Equal(StepStatus.Testing, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
        }

        [Fact]
        public void Profiles_need_a_tested_limit_and_split_it_in_five()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            var g = Gpu(v);
            Assert.Null(GpuProfiles.Verified(s.State(g.GpuId)));
            Assert.Equal(MacmApplyResult.NotAvailable, s.ApplyProfile(g, 3)); // nothing tested: nothing applied
            for (var n = 0; n < 3; n++) Assert.Equal(MacmApplyResult.Applied, Step(s, v));
            var verified = GpuProfiles.Verified(s.State(g.GpuId));
            Assert.NotNull(verified); Assert.False(verified.ContainsKey("ThermalLimit"));
            g = Gpu(v);
            var top = GpuProfiles.For(g, verified, 5); var mid = GpuProfiles.For(g, verified, 3); var low = GpuProfiles.For(g, verified, 1);
            foreach (var k in top.Keys)
            {
                var c = g.Control(k);
                Assert.Equal(c.Default, low[k]);
                Assert.Equal(Math.Max(c.Default, verified[k]) - (k == "PowerLimit" ? 0 : (Math.Max(c.Default, verified[k]) - c.Default) % 1000), top[k]);
                Assert.InRange(mid[k], low[k], top[k]);
                if (k != "PowerLimit") Assert.Equal(0, (mid[k] - c.Default) % 1000); // whole MHz
            }
            Assert.Equal(MacmApplyResult.Applied, s.ApplyProfile(Gpu(v), 1));
            Assert.Equal(83, v.GetEntry(0, ThermalCur)); // never touched
            Assert.Equal(Gpu(v).PowerLimit.Default, v.GetEntry(0, PowerCur));
            Assert.Contains(_log, l => l.Contains("profile 1"));
        }

        [Fact]
        public void Afterburner_slot_keeps_other_lines_and_sections()
        {
            var lines = new List<string> { "[Startup]", "Format=2", "CoreClkBoost=", "", "[Profile2]", "Format=2", "ThermalLimit=83", "CoreClkBoost=1000", "VFCurve=00AB", "[Profile3]", "PowerLimit=90" };
            var r = AfterburnerProfiles.Set(lines, "Profile2", new Dictionary<string, int> { { "CoreBoost", 50000 }, { "PowerLimit", 110 } });
            Assert.Equal(new[] { "[Startup]", "Format=2", "CoreClkBoost=", "", "[Profile2]", "Format=2", "ThermalLimit=83", "CoreClkBoost=50000", "VFCurve=", "PowerLimit=110", "[Profile3]", "PowerLimit=90" }, r);
            var added = AfterburnerProfiles.Set(new List<string> { "[Startup]", "Format=2" }, "Profile5", new Dictionary<string, int> { { "MemoryBoost", 200000 } });
            Assert.Equal(new[] { "[Startup]", "Format=2", "", "[Profile5]", "Format=2", "MemClkBoost=200000" }, added);
            var path = Path.Combine(_dir, "gpu.cfg"); File.WriteAllLines(path, lines);
            AfterburnerProfiles.Write(path, 4, new Dictionary<string, int> { { "PowerLimit", 100 } });
            AfterburnerProfiles.Write(path, 4, new Dictionary<string, int> { { "PowerLimit", 105 } });
            Assert.Equal(lines, File.ReadAllLines(path + ".opticx-backup")); // the copy is the original, not the first write
            Assert.Contains("PowerLimit=105", File.ReadAllLines(path));
            Assert.Throws<ArgumentOutOfRangeException>(() => AfterburnerProfiles.Write(path, 6, new Dictionary<string, int>()));
        }
}
}
