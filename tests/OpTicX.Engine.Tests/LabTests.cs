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
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class LabTests : IDisposable
    {
        const string Gpu = GameGpu.Root, Global = "DirectXUserGlobalSettings";
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-lab-" + Guid.NewGuid().ToString("N"));
        readonly FakeRegistry _reg = new FakeRegistry();
        readonly BackupStore _backup;
        public LabTests() { _backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")); }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        // ---- one name of a shared "a=1;b=2;" value

        RegistryChange Windowed() => new RegistryChange(new RegistrySpec { Path = Gpu, Name = Global, Part = "SwapEffectUpgradeEnable", Kind = "string", Applied = "1", Default = Values.Absent }, _reg);
        void Text(string v) => _reg.SetValue(Gpu, Global, v, RegistryValueKind.String);
        string Text() => _reg.GetValue(Gpu, Global) as string;

        [Theory]
        [InlineData(null, "SwapEffectUpgradeEnable=1;", null)]
        [InlineData("VRROptimizeEnable=0;", "VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", "VRROptimizeEnable=0;")]
        [InlineData("SwapEffectUpgradeEnable=0;AutoHDREnable=1", "AutoHDREnable=1;SwapEffectUpgradeEnable=1;", "AutoHDREnable=1;")]
        public void Part_ChangesOnlyItsOwnName(string before, string on, string off)
        {
            if (before != null) Text(before);
            var c = Windowed();
            c.Write("1"); Assert.Equal(on, Text()); Assert.Equal("1", c.ReadCurrent());
            c.Write(Values.Absent); Assert.Equal(off, Text()); Assert.Equal(Values.Absent, c.ReadCurrent());
        }

        [Fact] public void Part_RefusesAnotherRegistryType()
        {
            _reg.SetValue(Gpu, Global, 1, RegistryValueKind.DWord);
            Assert.Throws<InvalidOperationException>(() => Windowed().Write("1"));
            Assert.Equal(1, _reg.GetValue(Gpu, Global));
        }

        // ---- GPU per game

        [Fact] public void GameGpu_ListsGames_AndItsSavedKeyFindsTheWayBack()
        {
            const string exe = @"D:\Games\C#;1\game.exe";
            Text("SwapEffectUpgradeEnable=1;");
            _reg.SetValue(Gpu, "Microsoft.Store_app!App", "GpuPreference=1;", RegistryValueKind.String);
            var e = new TweakEngine(_backup, _ => new List<IChange>(), _ => true, _ => { }, () => false);
            e.SetValue(GameGpu.Change(exe, _reg), "2", "t");
            Assert.Equal("GpuPreference=2;", _reg.GetValue(Gpu, exe));
            Assert.Equal(new[] { new KeyValuePair<string, string>(exe, "2") }, GameGpu.List(_reg));
            var key = Assert.Single(e.SavedKeys(Scope.User, GameGpu.KeyPrefix));
            Assert.True(e.RevertValue(GameGpu.FromKey(key, _reg), "t"));
            Assert.Null(_reg.GetValue(Gpu, exe));
            Assert.Null(GameGpu.FromKey(Windowed().Key, _reg)); // the global value is another option's
        }

        // ---- Frame Latency per game (extension)

        [Fact] public void GameLatency_ListsGames_FlipAndBoth_AndRevertsWithoutTouchingTheGlobalOption()
        {
            const string a = @"D:\Games\a.exe", b = @"D:\Games\b.exe";
            Text("SwapEffectUpgradeEnable=1;"); // the global windowed option, not a game
            _reg.SetValue(Gpu, "Microsoft.Store_app!App", "SwapEffectUpgradeEnable=1;", RegistryValueKind.String); // a store app has no path
            var e = new TweakEngine(_backup, _ => new List<IChange>(), _ => true, _ => { }, () => false);
            e.SetValue(GameLatency.Change(a, GameLatency.Flip, _reg), "1", "t");
            e.SetValue(GameLatency.Change(b, GameLatency.Flip, _reg), "1", "t");
            e.SetValue(GameLatency.Change(b, GameLatency.Vrr, _reg), "1", "t");
            Assert.Equal("SwapEffectUpgradeEnable=1;", _reg.GetValue(Gpu, a));
            Assert.Equal("SwapEffectUpgradeEnable=1;VRROptimizeEnable=1;", _reg.GetValue(Gpu, b));
            Assert.Equal(new[] { new KeyValuePair<string, string>(a, "flip"), new KeyValuePair<string, string>(b, "both") }, GameLatency.List(_reg));
            // the global value carries the same names but is not a game, so it is never taken for one
            Assert.Null(GameLatency.FromKey(Windowed().Key, _reg));
            foreach (var key in e.SavedKeys(Scope.User, GameLatency.KeyPrefix))
            { var c = GameLatency.FromKey(key, _reg); if (c != null) e.RevertValue(c, "t"); }
            Assert.Null(_reg.GetValue(Gpu, a));
            Assert.Null(_reg.GetValue(Gpu, b));
            Assert.Equal("SwapEffectUpgradeEnable=1;", Text()); // the global option is left alone
            Assert.Empty(GameLatency.List(_reg));
        }

        // ---- TCP

        // Answers the listing from its own state and applies Set-... like Windows would.
        class FakeTcp : ICommandRunner
        {
            public readonly Dictionary<string, string> State = new Dictionary<string, string> { ["AutoTuningLevelLocal"] = "Normal", ["EcnCapability"] = "Disabled", ["Timestamps"] = "Allowed", ["ReceiveSegmentCoalescing"] = "Enabled" };
            public readonly List<string> Sets = new List<string>(); public int Reads; public bool Policy, Broken;
            public CommandResult Run(string exe, string args)
            {
                if (Broken) return new CommandResult { ExitCode = 1, Output = "x" };
                if (!args.Contains("\"Set-")) { Reads++; return new CommandResult { Output = string.Join("\r\n", State.Select(s => s.Key + "=" + s.Value)) }; }
                Sets.Add(args);
                if (!Policy) foreach (var k in State.Keys.ToList()) { var i = args.IndexOf("-" + k + " ", StringComparison.Ordinal); if (i >= 0) State[k] = args.Substring(i + k.Length + 2).Split(' ')[0]; }
                return new CommandResult { Output = "" };
            }
        }
        static TcpGlobalChange Tcp(ICommandRunner r, string name, string on, string off) => new TcpGlobalChange(new TcpGlobalSpec { Name = name, Applied = on, Default = off }, r);

        [Fact] public void Tcp_AppliesAndPutsBack_ReadingOnceForAll()
        {
            var run = new FakeTcp();
            TcpGlobalChange rsc = Tcp(run, "ReceiveSegmentCoalescing", "Disabled", "Enabled"), time = Tcp(run, "Timestamps", "Enabled", "Allowed");
            Assert.Equal("Enabled", rsc.ReadCurrent()); Assert.Equal("Allowed", time.ReadCurrent()); Assert.Equal(1, run.Reads);
            rsc.Write("Disabled"); time.Write("Enabled"); time.Write("Allowed");
            Assert.Equal("Disabled", rsc.ReadCurrent()); Assert.Equal("Allowed", time.ReadCurrent());
            Assert.Contains("Set-NetOffloadGlobalSetting", run.Sets[0]); Assert.Contains("Set-NetTCPSetting -SettingName Internet", run.Sets[1]);
        }

        [Fact] public void Tcp_SaysWhenWindowsKeepsTheOldValue_AndNeverWritesUnknownOnes()
        {
            var run = new FakeTcp { Policy = true };
            var c = Tcp(run, "EcnCapability", "Enabled", "Disabled");
            Assert.Throws<InvalidOperationException>(() => c.Write("Enabled"));
            run.Sets.Clear();
            Assert.Throws<ArgumentException>(() => c.Write("Enabled; calc")); Assert.Empty(run.Sets);
            Assert.False(Tcp(new FakeTcp { Broken = true }, "EcnCapability", "Enabled", "Disabled").TargetExists());
        }

        // ---- Ultimate Performance

        const string Bal = PowerSchemeChange.BalancedGuid, Ult = PowerSchemeChange.UltimateGuid;
        static PowerSchemeChange Ultimate(ICommandRunner r) => new PowerSchemeChange(new PowerSchemeSpec { Applied = "ultimate", Default = "balanced" }, r);

        [Fact] public void Ultimate_CopiesWindowsPlan_AndDeletesOnlyThatCopy()
        {
            var run = new FakeCommandRunner();
            run.Results["powercfg.exe /list"] = new CommandResult { Output = "GUID: " + Bal };
            Ultimate(run).Write("ultimate");
            Assert.Equal(new[] { "/list", "/duplicatescheme " + PowerSchemeChange.UltimateSource + " " + Ult, "/setactive " + Ult }, run.Calls.Select(c => c.Value));
            run.Calls.Clear();
            run.Results["powercfg.exe /list"] = new CommandResult { Output = "GUID: " + Bal + "\nGUID: " + Ult };
            Ultimate(run).Write(Bal);
            Assert.Equal(new[] { "/setactive " + Bal, "/delete " + Ult }, run.Calls.Select(c => c.Value).Where(a => a != "/list"));
        }

        [Fact] public void Ultimate_KeepsItsOwnOriginal() =>
            Assert.NotEqual(new PowerSchemeChange(new PowerSchemeSpec { Applied = "opticx", Default = "balanced" }, null).Key, Ultimate(null).Key);

        // ---- one at a time

        [Fact] public void Exclusive_UndoesTheOtherFirst_AndAFailureTouchesNothing()
        {
            TweakDefinition T(string id, string group) => new TweakDefinition { Id = id, Type = "toggle", Exclusive = group };
            var all = new[] { T("a", "timers"), T("b", "timers"), T("c", null), T("d", "plan") };
            var value = all.ToDictionary(t => t.Id, t => new FakeChange(t.Id, "0", "1", "0"));
            var e = new TweakEngine(_backup, t => new IChange[] { value[t.Id] }, _ => true, _ => { }, () => false) { Tweaks = all };
            foreach (var t in all.Where(t => t.Id != "b")) e.Apply(t);
            e.Apply(all[1]);
            Assert.Equal(new[] { TweakState.NotApplied, TweakState.Applied, TweakState.Applied, TweakState.Applied }, all.Select(e.Detect));
            Assert.False(e.HasOriginals(all[0]));

            var stuck = new Stuck("b"); var mine = new FakeChange("a", "0", "1", "0");
            var f = new TweakEngine(_backup, t => new IChange[] { t.Id == "b" ? stuck : mine }, _ => true, _ => { }, () => false) { Tweaks = all.Take(2).ToList() };
            Assert.Throws<InvalidOperationException>(() => f.Apply(all[0]));
            Assert.Equal("0", mine.ReadCurrent());
        }
        class Stuck : FakeChange { public Stuck(string key) : base(key, "1", "1", "0") { } public override void Write(string value) => throw new InvalidOperationException("denied"); }

        // ---- repairs

        [Fact] public void TimersRepair_IsOk_WhenNothingIsLeft()
        {
            var run = new FakeCommandRunner { Default = new CommandResult { ExitCode = 1, Output = "element not found" } };
            run.Results["bcdedit.exe /enum {current}"] = new CommandResult { Output = "identifier {current}" };
            var r = Repairs.All(run, run, _reg).Single(x => x.Id == "timers");
            Assert.True(Repairs.Run(r, null).Ok);
            run.Results["bcdedit.exe /enum {current}"] = new CommandResult { Output = "useplatformclock Yes" };
            Assert.Equal("useplatformclock", Assert.Single(Repairs.Run(r, null).Errors));
        }

        [Fact] public void Validator_KeepsExperimentalOutOfProfiles()
        {
            var t = new TweakDefinition { Id = "x", Experimental = true, Profiles = new List<string> { "hardcore" } };
            Assert.Contains(CatalogValidator.Validate(new Catalog.Catalog { Tweaks = { t } }), m => m.Contains("experimental in a profile"));
        }
    }
}
