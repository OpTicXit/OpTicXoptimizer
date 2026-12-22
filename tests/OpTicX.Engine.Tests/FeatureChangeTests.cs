using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class FeatureChangeTests : System.IDisposable
    {
        class Store : IFeatureStore { public FeatureState Now; public FeatureState Query(uint id) => Now; }

        readonly FakeRegistry _reg = new FakeRegistry();
        readonly Store _store = new Store();
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-feature-" + System.Guid.NewGuid().ToString("N"));
        readonly TweakDefinition _t = new TweakDefinition { Id = "f", Type = "toggle", Changes = new List<ChangeSpec> { new ChangeSpec { Feature = new FeatureSpec { Id = 58989092 } } } };
        const string Path1 = FeatureChange.Root + "1213986446";

        TweakEngine Engine() => new TweakEngine(new BackupStore(Path.Combine(_dir, "m"), Path.Combine(_dir, "u")), new ChangeFactory(_reg, null, null) { Features = _store }.Create, _ => true, _ => { });
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        // Seen in the registry of a real Windows 11 26300.
        [Theory, InlineData(58989092u, 1213986446u), InlineData(58989177u, 4066113166u)]
        public void StoredId_IsTheNameWindowsUses(uint id, uint stored) => Assert.Equal(stored, FeatureChange.StoredId(id));

        [Fact]
        public void Off_ApplyWritesTheUsersChoice_UndoLeavesNothing()
        {
            _store.Now = new FeatureState { Priority = 4, Enabled = FeatureState.Off };
            var e = Engine();
            Assert.Equal(TweakState.NotApplied, e.Detect(_t));
            Assert.True(e.Apply(_t));
            Assert.Equal(2, _reg.GetValue(Path1, "EnabledState")); Assert.Equal(0, _reg.GetValue(Path1, "EnabledStateOptions"));
            Assert.Equal(TweakState.Applied, e.Detect(_t)); Assert.False(e.FromWindows(_t));
            _store.Now = new FeatureState { Priority = FeatureState.User, Enabled = FeatureState.On }; // after the restart
            e.Revert(_t);
            Assert.Empty(_reg.Values);
            Assert.Equal(TweakState.NotApplied, e.Detect(_t)); // still in use until the next restart, but no longer chosen
        }

        [Fact]
        public void OnInsideWindows_IsAppliedAndNeverWritten()
        {
            _store.Now = new FeatureState { Priority = FeatureState.Fixed, Enabled = FeatureState.On };
            var e = Engine();
            Assert.Equal(TweakState.Applied, e.Detect(_t)); Assert.True(e.FromWindows(_t));
            e.Apply(_t); e.Revert(_t); e.RestoreDefaults(_t);
            Assert.Empty(_reg.Values); Assert.False(e.HasOriginals(_t));
        }

        [Fact]
        public void UnknownOrFixedOff_IsNotOffered()
        {
            Assert.Equal(TweakState.NotCompatible, Engine().Detect(_t));
            _store.Now = new FeatureState { Priority = FeatureState.Fixed, Enabled = FeatureState.Off };
            Assert.Equal(TweakState.NotCompatible, Engine().Detect(_t));
            Assert.False(Engine().Apply(_t)); Assert.Empty(_reg.Values);
        }

        [Fact]
        public void ChoiceOfAnotherTool_ComesBackOnUndo()
        {
            _store.Now = new FeatureState { Priority = FeatureState.User, Enabled = FeatureState.Off };
            _reg.SetValue(Path1, "EnabledState", 1, Microsoft.Win32.RegistryValueKind.DWord);
            var e = Engine();
            e.Apply(_t); e.Revert(_t);
            Assert.Equal(1, _reg.GetValue(Path1, "EnabledState"));
        }

        // Reading only: whatever this PC answers, an unknown number is null and nothing throws.
        [Fact] public void RealWindows_UnknownNumberIsNull() => Assert.Null(new WindowsFeatureStore().Query(1));
    }
}
