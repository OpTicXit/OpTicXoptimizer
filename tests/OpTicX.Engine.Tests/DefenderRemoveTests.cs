using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DefenderRemoveTests : IDisposable
    {
        static readonly Dictionary<string, int> Defaults = new Dictionary<string, int>
        { { "WinDefend", 2 }, { "WdNisSvc", 3 }, { "WdNisDrv", 3 }, { "WdFilter", 0 }, { "WdBoot", 0 }, { "Sense", 3 } };

        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-dr-" + Guid.NewGuid().ToString("N"));
        readonly FakeRegistry _reg = new FakeRegistry();
        readonly FakeCommandRunner _normal = new FakeCommandRunner();
        readonly FakeCommandRunner _trusted = new FakeCommandRunner();

        public DefenderRemoveTests()
        {
            Directory.CreateDirectory(_dir);
            foreach (var kv in Defaults)
                _reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + kv.Key, "Start", kv.Value, RegistryValueKind.DWord);
        }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        static TweakDefinition Real()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var t = CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog")).Tweaks.Single(x => x.Id == "defender-remove");
            return t;
        }

        ChangeFactory Factory() => new ChangeFactory(_reg, _normal, new NullScheduler(), _trusted);
        TweakEngine Engine(bool compatible = true) => new TweakEngine(
            new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")),
            Factory().Create, t => compatible, s => { }, () => false);

        [Fact] public void DefenderRemove_UsesTrustedInstallerForServices()
        {
            var t = Real();
            Assert.Empty(t.Profiles);
            Assert.DoesNotContain("undo-only", t.Conditions); // back 2026-12-22 at the author's request, by hand only
            Assert.Equal("high", t.Risk);
            Assert.Equal(7, t.Changes.Count(c => c.Service != null && c.Service.TrustedInstaller)); // MDCoreSvc is not on this fake PC: skipped, not a reason to refuse
            Assert.True(Engine().Apply(t));
            Assert.Equal(6, _trusted.Calls.Count(c => c.Value.Contains("start= disabled")));
            Assert.Empty(_normal.Calls);
        }

        class Tasks : ITaskScheduler, ITaskNames
        {
            public readonly Dictionary<string, bool> All = new Dictionary<string, bool> { [@"\MicrosoftEdgeUpdateTaskMachineCore{1}"] = true, [@"\MicrosoftEdgeUpdateTaskMachineUA{2}"] = true, [@"\Other"] = true };
            public bool? IsEnabled(string path) => All.TryGetValue(path, out var on) ? on : (bool?)null;
            public void SetEnabled(string path, bool enabled) => All[path] = enabled;
            public IReadOnlyList<string> StartingWith(string path) => All.Keys.Where(k => k.StartsWith(path)).ToList();
        }

        // The end of these names is different on every PC.
        [Fact] public void EdgeUpdate_FindsItsTasksByTheStartOfTheName_AndSkipsAMissingService()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            var t = CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog")).Tweaks.Single(x => x.Id == "edge-update-manual");
            var tasks = new Tasks();
            var e = new TweakEngine(new BackupStore(Path.Combine(_dir, "em.json"), Path.Combine(_dir, "eu.json")), new ChangeFactory(_reg, _normal, tasks, _trusted).Create, x => true, s => { }, () => false);
            Assert.Equal(TweakState.NotApplied, e.Detect(t));
            Assert.True(e.Apply(t)); Assert.Equal(TweakState.Applied, e.Detect(t));
            Assert.Equal(new[] { @"\Other" }, tasks.All.Where(x => x.Value).Select(x => x.Key));
            e.Revert(t); Assert.All(tasks.All, x => Assert.True(x.Value));
        }

        [Fact] public void NormalService_StillUsesNormalRunner()
        {
            _reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\Spooler", "Start", 2, RegistryValueKind.DWord);
            var t = new TweakDefinition { Id = "x", Type = "toggle", Changes = new List<ChangeSpec> {
                new ChangeSpec { Service = new ServiceSpec { Name = "Spooler", Applied = "disabled", Default = "auto" } } } };
            foreach (var c in Factory().Create(t)) c.Write("disabled");
            Assert.Single(_normal.Calls);
            Assert.Empty(_trusted.Calls);
        }

        [Fact] public void DefenderRemove_NotCompatibleWithTamperOn()
        {
            var t = Real();
            Assert.Contains("tamper-off", t.Conditions);
            Assert.False(Compatibility.IsCompatible(t, new SystemInfo(22631, false, new List<string>(), true)));
        }

        [Fact] public void Withdrawn_option_is_never_applied_but_still_undone()
        {
            var t = Real();
            var e = Engine();
            e.Apply(t); // applied by an older version
            t.Conditions.Add("undo-only");
            Assert.True(e.HasOriginals(t));
            var calls = _trusted.Calls.Count;
            Assert.False(e.Apply(t));
            Assert.Equal(calls, _trusted.Calls.Count); // nothing written
            foreach (var n in Defaults.Keys) _reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + n, "Start", 4, RegistryValueKind.DWord);
            e.RevertSaved(t);
            Assert.True(_trusted.Calls.Count > calls); // the undo still runs
        }

        [Fact] public void DefenderRemove_RevertSurvivesMissingServiceOriginal()
        {
            var t = Real();
            var e = Engine();
            e.Apply(t);
            // The fake runner does not touch the registry, so mimic sc.exe having disabled the services.
            foreach (var n in Defaults.Keys)
                _reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + n, "Start", 4, RegistryValueKind.DWord);
            var before = _trusted.Calls.Count;
            e.RevertSaved(t);
            // First revert restored each service's saved original (the fake registry still held the defaults).
            var restores = _trusted.Calls.Skip(before).Select(c => c.Value).ToList();
            Assert.Equal(6, restores.Count);
            Assert.Contains(restores, a => a.Contains("WinDefend") && a.Contains("start= auto"));
            Assert.Contains(restores, a => a.Contains("WdFilter") && a.Contains("start= boot"));
            Assert.Contains(restores, a => a.Contains("Sense") && a.Contains("start= demand"));
            var calls = _trusted.Calls.Count;
            e.RevertSaved(t); // originals already gone: skipped, no throw, no more commands
            Assert.Equal(calls, _trusted.Calls.Count);
        }

        class NullScheduler : ITaskScheduler
        {
            public bool? IsEnabled(string path) => null;
            public void SetEnabled(string path, bool enabled) { }
        }
    }
}
