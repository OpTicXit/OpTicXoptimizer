using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Hardware;
using Xunit;

namespace OpTicX.Engine.Tests
{
    /// <summary>Microsoft Defender stand-in: holds the state the tests set, records every write and can pretend Windows
    /// ignored a preference (OnApply returns false), so the store's verify-and-keep path is exercised without a real PC.</summary>
    public class FakeDefender : IDefender
    {
        public bool Available { get; set; } = true;
        public DefenderReadings Readings = new DefenderReadings
        {
            WmiAvailable = true, AntivirusEnabled = true, RealTimeProtectionEnabled = true, AntispywareEnabled = true,
            BehaviorMonitorEnabled = true, IsTamperProtected = true, RunningMode = "Normal", Others = new OtherAntivirus[0],
        };
        public DefenderPrefs Prefs = new DefenderPrefs
        {
            ScanAvgCpuLoadFactor = 50, ScanOnlyIfIdleEnabled = false, DisableCpuThrottleOnIdleScans = true,
            RandomizeScheduleTaskTimes = false, DisableCatchupQuickScan = false, DisableCatchupFullScan = false,
            ExclusionPaths = new List<string>(),
        };
        public DefenderActivity Act = new DefenderActivity { Running = true, WorkingSetBytes = 180L * 1024 * 1024 };
        public readonly List<string> Added = new List<string>();
        public readonly List<DefenderPrefs> Writes = new List<DefenderPrefs>();
        public Func<DefenderPrefs, bool> OnApply; // false = Windows did not take it

        public DefenderReadings ReadStatus() => Readings;
        public DefenderPrefs ReadPrefs() => Prefs.Clone();
        public DefenderActivity ReadActivity() => Act;

        public void ApplyPrefs(DefenderPrefs t)
        {
            Writes.Add(t);
            if (OnApply != null && !OnApply(t)) return;
            if (t.ScanAvgCpuLoadFactor.HasValue) Prefs.ScanAvgCpuLoadFactor = t.ScanAvgCpuLoadFactor;
            if (t.ScanOnlyIfIdleEnabled.HasValue) Prefs.ScanOnlyIfIdleEnabled = t.ScanOnlyIfIdleEnabled;
            if (t.DisableCpuThrottleOnIdleScans.HasValue) Prefs.DisableCpuThrottleOnIdleScans = t.DisableCpuThrottleOnIdleScans;
            if (t.RandomizeScheduleTaskTimes.HasValue) Prefs.RandomizeScheduleTaskTimes = t.RandomizeScheduleTaskTimes;
            if (t.DisableCatchupQuickScan.HasValue) Prefs.DisableCatchupQuickScan = t.DisableCatchupQuickScan;
            if (t.DisableCatchupFullScan.HasValue) Prefs.DisableCatchupFullScan = t.DisableCatchupFullScan;
        }

        public void AddExclusion(string p) { if (!Added.Contains(p)) Added.Add(p); Prefs.ExclusionPaths = Added.ToList(); }
        public bool KeepExclusions; // Windows ignores the removal
        public void RemoveExclusion(string p) { if (KeepExclusions) return; Added.Remove(p); Prefs.ExclusionPaths = Added.ToList(); }
    }

    public class DefenderStatusTests
    {
        static DefenderReadings Base() => new DefenderReadings { WmiAvailable = true, AntivirusEnabled = true, RealTimeProtectionEnabled = true, RunningMode = "Normal", Others = new OtherAntivirus[0] };

        [Fact]
        public void Active_WhenOnAndRealTimeAndNormal()
        {
            var a = DefenderAssessment.Evaluate(Base());
            Assert.Equal(DefenderState.Active, a.State);
            Assert.True(a.RealTime);
        }

        [Fact]
        public void Passive_FromRunningMode()
        {
            var r = Base(); r.RunningMode = "Passive";
            Assert.Equal(DefenderState.Passive, DefenderAssessment.Evaluate(r).State);
            var r2 = Base(); r2.RunningMode = "SxS Passive Mode";
            Assert.Equal(DefenderState.Passive, DefenderAssessment.Evaluate(r2).State);
        }

        [Fact]
        public void ThirdParty_WhenAnotherAvEnabled_AndDefenderNormal()
        {
            var r = Base(); r.Others = new[] { new OtherAntivirus { Name = "Kaspersky", Enabled = true, UpToDate = true } };
            var a = DefenderAssessment.Evaluate(r);
            Assert.Equal(DefenderState.ThirdParty, a.State);
            Assert.True(a.HasActiveOtherAntivirus);
            Assert.Equal("Kaspersky", a.OtherAntivirusName);
        }

        [Fact]
        public void RealtimeOff_WhenOnButRealTimeOff()
        {
            var r = Base(); r.RealTimeProtectionEnabled = false;
            Assert.Equal(DefenderState.RealtimeOff, DefenderAssessment.Evaluate(r).State);
        }

        [Fact]
        public void Disabled_WhenWmiGone_OrAntivirusOff()
        {
            Assert.Equal(DefenderState.Disabled, DefenderAssessment.Evaluate(new DefenderReadings { WmiAvailable = false }).State);
            var r = Base(); r.AntivirusEnabled = false;
            Assert.Equal(DefenderState.Disabled, DefenderAssessment.Evaluate(r).State);
        }
    }

    public class DefenderTuningStoreTests
    {
        static string File0() => Path.Combine(Path.GetTempPath(), "opticx-def-" + Path.GetRandomFileName(), "defender-tune.txt");

        [Fact]
        public void Optimize_AppliesLowImpact_AndRemembersOriginal()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            Assert.False(store.Optimized);
            store.Optimize();
            Assert.True(store.Optimized);
            Assert.Equal(20, d.Prefs.ScanAvgCpuLoadFactor);
            Assert.True(d.Prefs.ScanOnlyIfIdleEnabled);
            Assert.False(d.Prefs.DisableCpuThrottleOnIdleScans);
            Assert.Equal(50, store.SavedOriginal().ScanAvgCpuLoadFactor); // the value from before is kept
        }

        [Fact]
        public void Undo_PutsOriginalBack_AndForgets()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            store.Optimize();
            store.Undo();
            Assert.False(store.Optimized);
            Assert.Equal(50, d.Prefs.ScanAvgCpuLoadFactor);
            Assert.False(d.Prefs.ScanOnlyIfIdleEnabled);
            Assert.True(d.Prefs.DisableCpuThrottleOnIdleScans);
        }

        [Fact]
        public void Optimize_Twice_DoesNotOverwriteSavedOriginal()
        {
            var d = new FakeDefender(); var file = File0(); var store = new DefenderTuningStore(d, file);
            store.Optimize();                 // saves 50, applies 20
            new DefenderTuningStore(d, file).Optimize(); // a fresh store on the same file must not record 20 as the "original"
            Assert.Equal(50, new DefenderTuningStore(d, file).SavedOriginal().ScanAvgCpuLoadFactor);
        }

        [Fact]
        public void Optimize_Throws_WhenWindowsDoesNotTake_AndDoesNotLookOptimized()
        {
            var d = new FakeDefender { OnApply = _ => false }; var store = new DefenderTuningStore(d, File0());
            Assert.Throws<InvalidOperationException>(() => store.Optimize());
            Assert.False(store.Optimized); Assert.False(store.HasChanges); // nothing moved, nothing to put back
        }

        [Fact]
        public void Optimize_HalfTaken_KeepsTheWayBack()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            d.OnApply = _ => { d.Prefs.ScanAvgCpuLoadFactor = 20; return false; };
            Assert.Throws<InvalidOperationException>(() => store.Optimize());
            Assert.True(store.Optimized); Assert.False(store.StillApplied(d.ReadPrefs()));
            d.OnApply = null; store.Undo();
            Assert.Equal(50, d.Prefs.ScanAvgCpuLoadFactor); Assert.False(store.HasChanges);
        }

        [Fact]
        public void Optimize_LeavesAlone_WhatThisWindowsDoesNotHave()
        {
            var d = new FakeDefender(); d.Prefs.DisableCpuThrottleOnIdleScans = null; var store = new DefenderTuningStore(d, File0());
            store.Optimize();
            Assert.Null(d.Writes.Single().DisableCpuThrottleOnIdleScans); Assert.True(store.StillApplied(d.ReadPrefs()));
            d.Prefs.ScanAvgCpuLoadFactor = null;
            Assert.Throws<InvalidOperationException>(() => new DefenderTuningStore(d, File0()).Optimize()); // unreadable: no original, no change
            Assert.Single(d.Writes);
        }

        [Fact]
        public void ExclusionAlone_IsNotOptimized_AndUndoOptimizeKeepsIt()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            store.AddExclusion(@"C:\OpTicXTest\MiJuego");
            Assert.False(store.Optimized); Assert.True(store.HasChanges);
            store.Optimize(); store.UndoOptimize();
            Assert.Single(d.Added); Assert.False(store.Optimized); Assert.True(store.HasChanges);
        }

        [Fact]
        public void AddExclusion_NeverTakesOverOneTheUserHad()
        {
            var d = new FakeDefender(); d.AddExclusion(@"C:\OpTicXTest\MiJuego"); var store = new DefenderTuningStore(d, File0());
            Assert.Throws<InvalidOperationException>(() => store.AddExclusion(@"c:\opticxtest\mijuego\"));
            store.Undo();
            Assert.Single(d.Added);
        }

        [Fact]
        public void Undo_ReportsExclusionsItCouldNotRemove_AndRemembersThem()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            store.AddExclusion(@"C:\OpTicXTest\MiJuego"); store.Optimize(); d.KeepExclusions = true;
            Assert.Throws<InvalidOperationException>(() => store.Undo());
            Assert.Equal(50, d.Prefs.ScanAvgCpuLoadFactor); Assert.Single(store.AddedExclusions());
        }

        [Fact]
        public void AddExclusion_IsRecorded_AndUndoRemovesIt()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            var path = @"C:\OpTicXTest\MiJuego"; // deep, not under any system/profile folder; no disk needed
            store.AddExclusion(path);
            Assert.Contains(d.Added, p => string.Equals(p, path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
            Assert.Single(store.AddedExclusions());
            store.Undo();
            Assert.Empty(d.Added);
            Assert.False(store.Optimized);
        }

        [Fact]
        public void RemoveExclusion_RefusesOnesOpTicXDidNotAdd()
        {
            var d = new FakeDefender(); var store = new DefenderTuningStore(d, File0());
            Assert.Throws<InvalidOperationException>(() => store.RemoveExclusion(@"D:\Something\Else"));
        }

        [Theory]
        [InlineData(@"C:\")]
        [InlineData(@"C:")]
        [InlineData(@"D:\Games")]            // a first-level folder is too broad
        [InlineData(@"\\server\share\x")]    // network
        [InlineData(@"D:\Games\*")]          // wildcard
        [InlineData("D:\\Games\\Assassin\u2019s")] // PowerShell takes the curly quote as a quote
        [InlineData("D:\\Games\\a\" b")]
        public void GuardExclusion_Rejects_BroadOrUnsafePaths(string path)
        {
            Assert.Throws<ArgumentException>(() => DefenderTuningStore.GuardExclusion(path));
        }

        [Fact]
        public void GuardExclusion_Rejects_SystemAndProfileFolders()
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Assert.Throws<ArgumentException>(() => DefenderTuningStore.GuardExclusion(win));
            Assert.Throws<ArgumentException>(() => DefenderTuningStore.GuardExclusion(Path.Combine(win, "Temp")));
            var down = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Assert.Throws<ArgumentException>(() => DefenderTuningStore.GuardExclusion(down));
        }

        [Fact]
        public void GuardExclusion_Allows_ASpecificGameFolder()
        {
            DefenderTuningStore.GuardExclusion(@"D:\Juegos\MiJuego");  // deep, non-system: no throw
        }
    }
}
