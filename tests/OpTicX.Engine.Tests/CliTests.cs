using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class CliTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-cli-" + Guid.NewGuid().ToString("N"));
        private readonly Dictionary<string, FakeChange> _changes = new Dictionary<string, FakeChange>();
        private readonly List<string> _log = new List<string>();
        private readonly List<string> _restoreCalls = new List<string>();
        private bool _restoreOk = true;
        private readonly CliContext _ctx;

        public CliTests()
        {
            Directory.CreateDirectory(_dir);
            var catalog = new Catalog.Catalog
            {
                Tweaks =
                {
                    T("b-id", "g1", "toggle", "seguro", "competitivo"),
                    T("a-id", "g1", "toggle", "competitivo"),
                    T("c-id", "g2", "toggle", "competitivo"),
                    T("act-id", "g1", "action", "competitivo"),
                }
            };
            _changes["a-id"] = new FakeChange("a", "0", "0", "1");   // applied
            _changes["b-id"] = new FakeChange("b", "1", "0", "1");   // not applied
            _changes["c-id"] = new FakeChange("c", "1", "0", "1");
            _changes["act-id"] = new FakeChange("act", "1", "0", "1");
            var backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json"));
            var engine = new TweakEngine(backup, t => new IChange[] { _changes[t.Id] }, t => true, _log.Add);
            _ctx = new CliContext
            {
                Catalog = catalog,
                Engine = engine,
                System = new SystemInfo(26100, false, new List<string>()),
                CreateRestorePoint = (d, log) => { _restoreCalls.Add(d); if (!_restoreOk) log("fail"); return _restoreOk; },
                ProfileFile = Path.Combine(_dir, "sub", "profile.txt"),
                Log = _log.Add,
            };
        }

        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private static TweakDefinition T(string id, string group, string type, params string[] profiles) =>
            new TweakDefinition { Id = id, Group = group, Type = type, Profiles = new List<string>(profiles) };

        private int Run(out string output, params string[] args)
        {
            var w = new StringWriter();
            var code = Cli.Run(args, _ctx, w);
            output = w.ToString();
            return code;
        }

        [Fact] public void ApplyGroup_OnlyAppliesMatchingGroupAndProfile()
        {
            var code = Run(out _, "--apply-group", "g1", "--profile", "seguro");
            Assert.Equal(0, code);
            Assert.Equal("0", _changes["b-id"].Value);
            Assert.Equal(0, _changes["a-id"].Writes);   // wrong profile
            Assert.Equal(0, _changes["c-id"].Writes);   // wrong group
            Assert.Equal(0, _changes["act-id"].Writes); // action type
        }

        [Fact] public void ApplyGroup_OneThrows_ContinuesAndReturns1()
        {
            _changes["b-id"].Exists = true;
            var ctx = _ctx;
            ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => { if (t.Id == "a-id") throw new InvalidOperationException("boom"); return new IChange[] { _changes[t.Id] }; },
                t => true, _log.Add);
            var code = Run(out var output, "--apply-group", "g1", "--profile", "competitivo");
            Assert.Equal(1, code);
            Assert.Contains("ERROR a-id: boom", output);
            Assert.Contains(_log, l => l.Contains("a-id") && l.Contains("boom"));
            Assert.Equal("0", _changes["b-id"].Value);
        }

        [Fact] public void Prepare_RestorePointFails_StillReturns0_AndWritesProfile()
        {
            _restoreOk = false;
            var code = Run(out _, "--prepare", "--profile", "extremo");
            Assert.Equal(0, code);
            Assert.Equal("OpTicXoptimizer", _restoreCalls[0]);
            Assert.Equal("extremo", File.ReadAllText(_ctx.ProfileFile));
        }

        [Fact] public void Detect_PrintsIdTabState_Sorted()
        {
            var code = Run(out var output, "--catalog", "x", "--detect");
            Assert.Equal(0, code);
            var nl = Environment.NewLine;
            Assert.Equal("a-id\tApplied" + nl + "b-id\tNotApplied" + nl + "c-id\tNotApplied" + nl, output);
        }

        [Fact] public void RevertAll_RevertsToggles()
        {
            Assert.Equal(0, Run(out _, "--revert-all"));
            Assert.Equal("1", _changes["a-id"].Value);
        }

        [Fact] public void UnknownArgs_Returns2()
        {
            Assert.Equal(2, Run(out var output, "--nope"));
            Assert.Contains("Usage", output);
            Assert.Equal(2, Run(out _));
            Assert.Equal(2, Run(out _, "--apply-group", "g1"));
        }

        [Fact] public void FileLog_PrefixesTimestampAndCreatesFolder()
        {
            var path = Path.Combine(_dir, "logs", "log.txt");
            new FileLog(path).Write("hello");
            Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d \| hello" + Environment.NewLine + "$", File.ReadAllText(path));
        }
    }
}
