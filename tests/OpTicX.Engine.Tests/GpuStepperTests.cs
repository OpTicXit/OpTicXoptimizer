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
            Assert.Equal(90, p.Values["ThermalLimit"]);
            Assert.Equal(MacmApplyResult.Applied, s.ApplyNext(Gpu(v), false, false, StartupApply.Off));
            Assert.Equal(120, v.GetEntry(0, PowerCur));
            Assert.Equal(90, v.GetEntry(0, ThermalCur));
            Assert.Equal(StepStatus.Testing, s.State("VEN_10DE&DEV_25A2").Steps.Single().Status);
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
        public void Laptop_never_touches_limits_and_uses_half_steps()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            var p = s.Next(Gpu(v), true, false);
            Assert.Equal(StepKind.CoreClock, p.Kind);
            Assert.Equal(7500, p.Values["CoreBoost"]);
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, laptop: true));
            Assert.Equal(7500, v.GetEntry(0, CoreBoostCur));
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
            Assert.Equal(MacmApplyResult.Applied, Step(s, v, true));
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            // next core step (22500) would pass Max 20000 -> core done, memory begins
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
            Assert.Equal(7500, v.GetEntry(0, CoreBoostCur));
            // desktop on battery is not restricted
            Assert.Null(s.Next(Gpu(v), false, false));   // still testing
        }

        [Fact]
        public void Unplug_mid_test_marks_interrupted_and_restores_without_done()
        {
            var v = FakeMacmView.Valid();
            var s = Stepper(v);
            Step(s, v, true);                                   // 7500 stable
            Step(s, v, true, stable: false);                    // 15000 testing
            Assert.Equal(15000, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(MacmApplyResult.Applied, s.MarkInterrupted(Gpu(v)));
            var st = s.State("VEN_10DE&DEV_25A2");
            Assert.Equal(StepStatus.Interrupted, st.Steps.Last().Status);
            Assert.False(st.CoreDone);
            Assert.Equal(7500, v.GetEntry(0, CoreBoostCur));
            Assert.Equal(15000, s.Next(Gpu(v), true, false).Values["CoreBoost"]);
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
            v.SetEntry(0, CoreBoostCur, 7500);                   // still applied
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
}
}
