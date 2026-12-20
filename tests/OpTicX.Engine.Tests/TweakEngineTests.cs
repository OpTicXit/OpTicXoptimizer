using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class TweakEngineTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-te-" + Guid.NewGuid().ToString("N"));
        private readonly BackupStore _backup;
        private readonly List<string> _log = new List<string>();
        private readonly TweakDefinition _t = new TweakDefinition { Id = "t1" };
        private bool _compatible = true;
        private bool _system;

        public TweakEngineTests()
        { _backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")); }

        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private TweakEngine Engine(params FakeChange[] changes) =>
            new TweakEngine(_backup, t => changes, t => _compatible, _log.Add, () => _system);

        class ThrowingChange : FakeChange
        {
            public ThrowingChange(string key, string value, string applied, string def) : base(key, value, applied, def) { }
            public override void Write(string value) { throw new InvalidOperationException("denied"); }
        }

        [Fact] public void Apply_FailedWrite_LeavesNoBackup()
        {
            var c = new ThrowingChange("a", "5", "0", "1");
            Assert.Throws<InvalidOperationException>(() => Engine(c).Apply(_t));
            Assert.False(_backup.TryGet(c.Scope, c.Key, out _));
            Assert.False(Engine(c).HasOriginals(_t));
        }

        class DeniedChange : FakeChange
        {
            public DeniedChange(string key, string value, string applied, string def) : base(key, value, applied, def) { }
            public override void Write(string value) { throw new UnauthorizedAccessException("Access to the registry key is denied."); }
        }

        [Fact] public void Apply_PermissionDenied_KeepsTheMessageAndTouchesNothing()
        {
            var c = new DeniedChange("a", "5", "0", "1");
            var e = Assert.Throws<UnauthorizedAccessException>(() => Engine(c).Apply(_t));
            Assert.Contains("denied", e.Message); // the UI shows this text, not a generic failure
            Assert.Equal("5", c.ReadCurrent());
            Assert.False(_backup.TryGet(c.Scope, c.Key, out _));
        }

        [Fact] public void Apply_FailingHalfway_IsPartialAndUndoesCleanly()
        {
            var first = new FakeChange("a", "5", "0", "1");
            var second = new ThrowingChange("b", "7", "0", "1");
            var engine = Engine(first, second);
            Assert.Throws<InvalidOperationException>(() => engine.Apply(_t));
            Assert.Equal(TweakState.Partial, engine.Detect(_t));
            Engine(first).Revert(_t);
            Assert.Equal("5", first.ReadCurrent());
            Assert.Equal("7", second.ReadCurrent());
        }

        [Fact] public void Apply_FailedWrite_KeepsOlderBackup()
        {
            var c = new ThrowingChange("a", "5", "0", "1");
            _backup.SaveIfAbsent(c.Scope, c.Key, "9");
            Assert.Throws<InvalidOperationException>(() => Engine(c).Apply(_t));
            Assert.True(_backup.TryGet(c.Scope, c.Key, out var v));
            Assert.Equal("9", v);
        }

        [Fact] public void Detect_AllApplied_IsApplied() =>
            Assert.Equal(TweakState.Applied, Engine(new FakeChange("a", "0", "0", "1"), new FakeChange("b", "0", "0", "1")).Detect(_t));

        [Fact] public void Detect_NoneApplied_IsNotApplied() =>
            Assert.Equal(TweakState.NotApplied, Engine(new FakeChange("a", "5", "0", "1"), new FakeChange("b", "5", "0", "1")).Detect(_t));

        [Fact] public void Detect_Mixed_IsPartial() =>
            Assert.Equal(TweakState.Partial, Engine(new FakeChange("a", "0", "0", "1"), new FakeChange("b", "5", "0", "1")).Detect(_t));

        [Fact] public void Detect_Incompatible_IsNotCompatible()
        {
            _compatible = false;
            Assert.Equal(TweakState.NotCompatible, Engine(new FakeChange("a", "0", "0", "1")).Detect(_t));
        }

        [Fact] public void Detect_MissingTarget_IsNotCompatible() =>
            Assert.Equal(TweakState.NotCompatible, Engine(new FakeChange("a", "0", "0", "1") { Exists = false }).Detect(_t));

        [Fact] public void Apply_SavesOriginal_ThenWrites()
        {
            var c = new FakeChange("a", "7", "0", "1");
            Engine(c).Apply(_t);
            Assert.Equal("0", c.Value);
            Assert.True(_backup.TryGet(Scope.Machine, "a", out var saved));
            Assert.Equal("7", saved);
        }

        [Fact] public void HasOriginals_AfterApply_True()
        {
            var e = Engine(new FakeChange("a", "7", "0", "1"));
            e.Apply(_t);
            Assert.True(e.HasOriginals(_t));
        }

        [Fact] public void HasOriginals_Untouched_False() =>
            Assert.False(Engine(new FakeChange("a", "7", "0", "1")).HasOriginals(_t));

        [Fact] public void HasOriginals_AfterRevert_False()
        {
            var e = Engine(new FakeChange("a", "7", "0", "1"));
            e.Apply(_t); e.Revert(_t);
            Assert.False(e.HasOriginals(_t));
        }

        [Fact] public void HasOriginals_WindowsReverted_TrueAndNotApplied()
        {
            var c = new FakeChange("a", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t);
            c.Value = "7";
            Assert.Equal(TweakState.NotApplied, e.Detect(_t));
            Assert.True(e.HasOriginals(_t));
        }

        [Fact] public void Apply_ThenRevert_RestoresOriginal()
        {
            var c = new FakeChange("a", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t); e.Revert(_t);
            Assert.Equal("7", c.Value);
            Assert.False(_backup.TryGet(Scope.Machine, "a", out _));
        }

        [Fact] public void Apply_AlreadyApplied_NoBackup_RevertWritesDefault()
        {
            var c = new FakeChange("a", "0", "0", "1");
            var e = Engine(c);
            e.Apply(_t);
            Assert.False(_backup.TryGet(Scope.Machine, "a", out _));
            e.Revert(_t);
            Assert.Equal("1", c.Value);
        }

        // Bulk reverts (--revert-all, profile change) touch only what OpTicX saved an original for.
        [Fact] public void RevertSaved_SkipsAppliedChangeWithoutOriginal()
        {
            var mine = new FakeChange("a", "7", "0", "1");
            var preexisting = new FakeChange("b", "0", "0", "1");
            var e = Engine(mine, preexisting);
            e.Apply(_t);
            e.RevertSaved(_t);
            Assert.Equal("7", mine.Value);
            Assert.Equal("0", preexisting.Value);
            Assert.Equal(0, preexisting.Writes);
        }

        [Fact] public void Apply_Twice_KeepsFirstOriginal()
        {
            var c = new FakeChange("a", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t);
            c.Value = "3";
            e.Apply(_t); e.Revert(_t);
            Assert.Equal("7", c.Value);
        }

        [Fact] public void Revert_ChangedSinceApply_RestoresSavedOriginal()
        {
            var c = new FakeChange("a", "5", "0", "1");
            _backup.SaveIfAbsent(Scope.Machine, "a", "7");
            Engine(c).Revert(_t);
            Assert.Equal("7", c.Value);
            Assert.False(_backup.TryGet(Scope.Machine, "a", out _));
        }

        [Fact] public void RestoreDefaults_WritesDefaultAndClearsBackup()
        {
            var c = new FakeChange("a", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t); e.RestoreDefaults(_t);
            Assert.Equal("1", c.Value);
            Assert.False(_backup.TryGet(Scope.Machine, "a", out _));
        }

        [Fact] public void Revert_SkipsMissingTarget_StillRevertsOthers()
        {
            var missing = new FakeChange("m", "0", "0", "1") { Exists = false };
            var ok = new FakeChange("a", "0", "0", "1");
            Engine(missing, ok).Revert(_t);
            Assert.Equal(0, missing.Writes);
            Assert.Equal("1", ok.Value);
        }

        [Fact] public void RestoreDefaults_SkipsMissingTarget_StillRestoresOthers()
        {
            var missing = new FakeChange("m", "7", "0", "1") { Exists = false };
            var ok = new FakeChange("a", "7", "0", "1");
            Engine(missing, ok).RestoreDefaults(_t);
            Assert.Equal(0, missing.Writes);
            Assert.Equal("1", ok.Value);
        }

        [Fact] public void Apply_Incompatible_DoesNothing()
        {
            _compatible = false;
            var c = new FakeChange("a", "7", "0", "1");
            Assert.False(Engine(c).Apply(_t));
            Assert.Equal("7", c.Value);
            Assert.Equal(0, c.Writes);
            Assert.Equal("skip | t1 | not compatible", Assert.Single(_log));
        }

        [Fact] public void Apply_Compatible_ReturnsTrue() => Assert.True(Engine(new FakeChange("a", "7", "0", "1")).Apply(_t));

        [Fact] public void RestoreDefaults_AlreadyDefault_NoWriteNoLog()
        {
            var c = new FakeChange("a", "1", "0", "1");
            Engine(c).RestoreDefaults(_t);
            Assert.Equal(0, c.Writes);
            Assert.Empty(_log);
        }

        [Fact] public void Revert_NoBackup_ChangedValue_DoesNotWrite()
        {
            // No saved original and the value is not the applied one: someone else set it, leave it.
            var c = new FakeChange("a", "5", "0", "1");
            Engine(c).Revert(_t);
            Assert.Equal("5", c.Value);
            Assert.Equal(0, c.Writes);
            Assert.Empty(_log);
        }

        [Fact] public void Revert_BackupEqualsCurrent_NoWriteNoLog()
        {
            // Saved original equals the applied value (e.g. hand-edited backup): nothing to write.
            var c = new FakeChange("a", "0", "0", "1");
            _backup.SaveIfAbsent(Scope.Machine, "a", "0");
            Engine(c).Revert(_t);
            Assert.Equal(0, c.Writes);
            Assert.Empty(_log);
            Assert.False(_backup.TryGet(Scope.Machine, "a", out _));
        }

        [Fact] public void RunningAsSystem_UserScopeChange_Refused()
        {
            _system = true;
            var user = new FakeChange("u", "7", "0", "1") { Scope = Scope.User };
            var machine = new FakeChange("m", "7", "0", "1");
            var e = Engine(machine, user);
            foreach (var act in new Action<TweakDefinition>[] { x => e.Apply(x), e.Revert, e.RestoreDefaults })
            {
                var ex = Assert.Throws<InvalidOperationException>(() => act(_t));
                Assert.Contains("HKCU would target the SYSTEM profile", ex.Message);
            }
            Assert.Equal(0, user.Writes);
            Assert.Equal(0, machine.Writes);
            Assert.Empty(_log);
        }

        [Fact] public void RunningAsSystem_MachineOnly_Allowed()
        {
            _system = true;
            var c = new FakeChange("m", "7", "0", "1");
            Engine(c).Apply(_t);
            Assert.Equal("0", c.Value);
        }

        [Fact] public void Apply_Logs_EachWrite()
        {
            Engine(new FakeChange("a", "7", "0", "1")).Apply(_t);
            Assert.Equal("apply | t1 | a | 7 -> 0", Assert.Single(_log));
        }

        [Fact] public void Apply_CorruptBackup_PropagatesAndDoesNotWrite()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(_backup.MachineFile, "garbage");
            var c = new FakeChange("a", "7", "0", "1");
            Assert.Throws<BackupCorruptException>(() => Engine(c).Apply(_t));
            Assert.Equal(0, c.Writes);
        }

        private TweakDefinition Toggle() => new TweakDefinition { Id = "tg", Type = "toggle" };

        [Fact] public void Detect_ToggleWithNoChanges_NotCompatible() =>
            Assert.Equal(TweakState.NotCompatible, Engine().Detect(Toggle()));

        [Fact] public void Apply_ToggleWithNoChanges_SkipsAndReturnsFalse()
        {
            Assert.False(Engine().Apply(Toggle()));
            Assert.Contains(_log, l => l.StartsWith("skip | tg"));
        }

        [Fact] public void SetValue_SavesOriginalOnce_ThenWrites()
        {
            var c = new FakeChange("k", "7", "0", "1");
            var e = Engine();
            e.SetValue(c, "1", "src");
            e.SetValue(c, "2", "src");
            Assert.Equal("2", c.Value);
            Assert.True(_backup.TryGet(Scope.Machine, "k", out var saved));
            Assert.Equal("7", saved);
            Assert.Contains("set | src | k | 7 -> 1", _log);
        }

        [Fact] public void RevertValue_RestoresOriginal_RemovesBackup()
        {
            var c = new FakeChange("k", "7", "0", "1");
            var e = Engine();
            e.SetValue(c, "2", "src");
            Assert.True(e.RevertValue(c, "src"));
            Assert.Equal("7", c.Value);
            Assert.False(_backup.TryGet(Scope.Machine, "k", out _));
            Assert.Contains("revert | src | k | 2 -> 7", _log);
        }

        [Fact] public void RevertValue_NoBackup_ReturnsFalse_NoWrite()
        {
            var c = new FakeChange("k", "7", "0", "1");
            Assert.False(Engine().RevertValue(c, "src"));
            Assert.Equal(0, c.Writes);
        }

        [Fact] public void ResetValue_WritesDefault_RemovesBackup()
        {
            var c = new FakeChange("k", "7", "0", "1");
            var e = Engine();
            e.SetValue(c, "2", "src");
            e.ResetValue(c, "9", "src");
            Assert.Equal("9", c.Value);
            Assert.False(_backup.TryGet(Scope.Machine, "k", out _));
            Assert.Contains("restore-defaults | src | k | 2 -> 9", _log);
        }

        [Fact] public void SetValue_SharesBackupWithTweak()
        {
            var c = new FakeChange("k", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t);
            e.SetValue(c, "5", "src");
            e.Revert(_t);
            Assert.Equal("7", c.Value);
        }
    }
}
