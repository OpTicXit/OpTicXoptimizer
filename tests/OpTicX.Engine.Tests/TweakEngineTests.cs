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

        public TweakEngineTests()
        { _backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")); }

        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private TweakEngine Engine(params FakeChange[] changes) =>
            new TweakEngine(_backup, t => changes, t => _compatible, _log.Add);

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

        [Fact] public void Apply_Twice_KeepsFirstOriginal()
        {
            var c = new FakeChange("a", "7", "0", "1");
            var e = Engine(c);
            e.Apply(_t);
            c.Value = "3";
            e.Apply(_t); e.Revert(_t);
            Assert.Equal("7", c.Value);
        }

        [Fact] public void Revert_NotApplied_DoesNotWrite()
        {
            var c = new FakeChange("a", "5", "0", "1");
            _backup.SaveIfAbsent(Scope.Machine, "a", "7");
            Engine(c).Revert(_t);
            Assert.Equal("5", c.Value);
            Assert.Equal(0, c.Writes);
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
            Engine(c).Apply(_t);
            Assert.Equal("7", c.Value);
            Assert.Empty(_log);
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
    }
}
