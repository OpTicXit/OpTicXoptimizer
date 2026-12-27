using System.Linq;
using OpTicX.Engine.Install;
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
        private readonly FakeCommandRunner _cmd = new FakeCommandRunner();
        private readonly CliContext _ctx;

        public CliTests()
        {
            Directory.CreateDirectory(_dir);
            var catalog = new Catalog.Catalog
            {
                Tweaks =
                {
                    T("b-id", "g1", "toggle", "seguro", "competitivo", "extremo", "torneo", "hardcore"),
                    T("a-id", "g1", "toggle", "competitivo", "extremo", "torneo", "hardcore"),
                    T("c-id", "g2", "toggle", "competitivo", "extremo", "torneo", "hardcore"),
                    T("act-id", "g1", "action", "competitivo", "extremo", "torneo", "hardcore"),
                }
            };
            _changes["a-id"] = new FakeChange("a", "1", "0", "1");   // not applied; Detect test sets it applied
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
                SessionFile = Path.Combine(_dir, "session", "playbook-session.txt"),
                Commands = _cmd, Registry = new FakeRegistry(),
                Activity = new ActivityLog(Path.Combine(_dir, "activity.txt")),
            };
        }

        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private static TweakDefinition T(string id, string group, string type, params string[] profiles) =>
            new TweakDefinition
            {
                Id = id, Group = group, Type = type, Risk = "low", Profiles = new List<string>(profiles),
                Name = new LocalizedText { Es = "n", En = "n" }, Does = new LocalizedText { Es = "d", En = "d" },
                Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\x", Name = id, Kind = "dword", Applied = "0", Default = "1" } } },
            };

        [Fact] public void BootGuard_WritesResultFile_AndReturns0()
        {
            _ctx.BootGuardFile = Path.Combine(_dir, "bg", "boot-guard.txt");
            _cmd.Results["bcdedit.exe /enum {current}"] = new CommandResult { ExitCode = 0, Output = "bootmenupolicy Legacy" };
            Assert.Equal(0, Run(out _, "--boot-guard"));
            var r = OpTicX.Engine.Install.BootGuardResult.Load(_ctx.BootGuardFile);
            Assert.Equal(OpTicX.Engine.Install.BootOutcome.Fixed, r.Menu);
            Assert.Equal(OpTicX.Engine.Install.BootOutcome.Ok, r.Recovery);
        }

        [Fact] public void BootGuard_Failure_Returns1_AndStillWritesFile()
        {
            _ctx.BootGuardFile = Path.Combine(_dir, "bg", "boot-guard.txt");
            _cmd.Results["reagentc.exe /enable"] = new CommandResult { ExitCode = 2, Output = "" };
            Assert.Equal(1, Run(out _, "--boot-guard"));
            Assert.Equal(OpTicX.Engine.Install.BootOutcome.Failed, OpTicX.Engine.Install.BootGuardResult.Load(_ctx.BootGuardFile).Recovery);
        }

        [Fact] public void BootGuard_ValidateArgs()
        {
            Assert.True(Cli.ValidateArgs(new[] { "--boot-guard" }));
            Assert.False(Cli.ValidateArgs(new[] { "--boot-guard", "--profile", "x" }));
        }

        [Fact] public void AutoUpdate_ValidateArgs()
        {
            Assert.True(Cli.ValidateArgs(new[] { "--auto-update" }));
            Assert.False(Cli.ValidateArgs(new[] { "--auto-update", "x" }));
            Assert.False(Cli.ValidateArgs(new[] { "--auto-update", "--profile", "x" }));
        }

        private int Run(out string output, params string[] args)
        {
            var w = new StringWriter();
            var code = Cli.Run(args, _ctx, w);
            output = w.ToString();
            return code;
        }

        [Fact] public void ApplyGroup_OnlyAppliesMatchingGroupAndProfile()
        {
            SetSession("seguro");
            var code = Run(out _, "--apply-group", "g1", "--profile", "seguro");
            Assert.Equal(0, code);
            Assert.Equal("0", _changes["b-id"].Value);
            Assert.Equal(0, _changes["a-id"].Writes);   // wrong profile
            Assert.Equal(0, _changes["c-id"].Writes);   // wrong group
            Assert.Equal(0, _changes["act-id"].Writes); // action type
        }

        [Fact] public void ApplyGroup_OneThrows_ContinuesAndReturns1()
        {
            SetSession("competitivo");
            // b-id is the first matching tweak in the catalog and throws; a-id comes after it.
            _ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => { if (t.Id == "b-id") throw new InvalidOperationException("boom"); return new IChange[] { _changes[t.Id] }; },
                t => true, _log.Add);
            var code = Run(out var output, "--apply-group", "g1", "--profile", "competitivo");
            Assert.Equal(1, code);
            Assert.Contains("ERROR b-id: boom", output);
            Assert.Contains(_log, l => l.Contains("b-id") && l.Contains("boom"));
            Assert.Equal("0", _changes["a-id"].Value); // later tweak still applied
        }

        [Fact] public void ApplyGroup_Incompatible_PrintsAndLogsSkip()
        {
            SetSession("competitivo");
            _ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => new IChange[] { _changes[t.Id] }, t => t.Id != "b-id", _log.Add, () => false);
            Assert.Equal(0, Run(out var output, "--apply-group", "g1", "--profile", "competitivo"));
            Assert.Contains("skip | b-id | not compatible", output);
            Assert.Contains("skip | b-id | not compatible", _log);
            Assert.Equal(0, _changes["b-id"].Writes);
            Assert.Equal("0", _changes["a-id"].Value);
        }

        class FailingChange : FakeChange
        {
            public FailingChange(string k) : base(k, "1", "0", "1") { }
            public override void Write(string value) => throw new InvalidOperationException("denied");
        }

        // Second change of a multi-change tweak fails: the first stays written with its backup.
        [Fact] public void ApplyGroup_SecondChangeFails_FirstKeptPartialRc1()
        {
            SetSession("seguro");
            var first = new FakeChange("b1", "1", "0", "1");
            var backup = new BackupStore(Path.Combine(_dir, "m3.json"), Path.Combine(_dir, "u3.json"));
            _ctx.Engine = new TweakEngine(backup, t => new IChange[] { first, new FailingChange("b2") }, t => true, _log.Add, () => false);
            Assert.Equal(1, Run(out var output, "--apply-group", "g1", "--profile", "seguro"));
            Assert.Contains("ERROR b-id: denied", output);
            Assert.Equal("0", first.Value);
            Assert.True(backup.TryGet(Scope.Machine, "b1", out var saved));
            Assert.Equal("1", saved);
            Assert.False(backup.TryGet(Scope.Machine, "b2", out _));
            Assert.Equal(TweakState.Partial, _ctx.Engine.Detect(_ctx.Catalog.Tweaks[0]));
        }

        [Fact] public void ApplyGroup_TamperOn_SaysWhy()
        {
            SetSession("competitivo");
            _ctx.Catalog.Tweaks[0].Conditions = new List<string> { "tamper-off" }; // b-id
            _ctx.System = new SystemInfo(26100, false, new List<string>(), true);
            _ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => new IChange[] { _changes[t.Id] }, t => Compatibility.IsCompatible(t, _ctx.System), _log.Add, () => false);
            Assert.Equal(0, Run(out var output, "--apply-group", "g1", "--profile", "competitivo"));
            Assert.Contains("skip | b-id | not compatible (tamper protection on)", output);
            Assert.Equal(0, _changes["b-id"].Writes);
        }

        [Fact] public void ApplyGroup_UserScopeAsSystem_ReportsErrorForThatTweak()
        {
            SetSession("competitivo");
            _changes["b-id"].Scope = Scope.User;
            _ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => new IChange[] { _changes[t.Id] }, t => true, _log.Add, () => true);
            Assert.Equal(1, Run(out var output, "--apply-group", "g1", "--profile", "competitivo"));
            Assert.Contains("ERROR b-id:", output);
            Assert.Contains("SYSTEM profile", output);
            Assert.Equal(0, _changes["b-id"].Writes);
            Assert.Equal("0", _changes["a-id"].Value); // machine-scope tweak still applied
        }

        [Fact] public void Prepare_RestorePointFails_StillReturns0_AndWritesProfile()
        {
            _restoreOk = false;
            var code = Run(out _, "--prepare", "--profile", "extremo");
            Assert.Equal(0, code);
            Assert.Equal("OpTicXoptimizer", _restoreCalls[0]);
            Assert.Contains("fail", _log);
            Assert.Equal("extremo", File.ReadAllText(_ctx.ProfileFile));
        }

        [Fact] public void Detect_PrintsIdTabState_Sorted()
        {
            _changes["a-id"].Value = "0";
            var code = Run(out var output, "--catalog", "x", "--detect");
            Assert.Equal(0, code);
            var nl = Environment.NewLine;
            Assert.Equal("a-id\tApplied" + nl + "b-id\tNotApplied" + nl + "c-id\tNotApplied" + nl, output);
        }

        [Fact] public void RevertAll_RevertsToggles()
        {
            _ctx.Engine.Apply(_ctx.Catalog.Tweaks[1]); // a-id
            Assert.Equal("0", _changes["a-id"].Value);
            Assert.Equal(0, Run(out _, "--revert-all"));
            Assert.Equal("1", _changes["a-id"].Value);
        }

        [Fact] public void RevertAll_WritesRevertAllActivity()
        {
            Assert.Equal(0, Run(out _, "--revert-all"));
            var e = Assert.Single(_ctx.Activity.ReadLast(5));
            Assert.Equal(ActivityKind.RevertAll, e.Kind);
            Assert.True(e.Ok);
        }

        [Fact] public void Finish_WritesPlaybookInstallActivity()
        {
            ArmFinish("competitivo");
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            var e = Assert.Single(_ctx.Activity.ReadLast(5));
            Assert.Equal(ActivityKind.PlaybookInstall, e.Kind);
            Assert.Equal("competitivo", e.Target);
            Assert.True(e.Ok);
        }

        [Fact] public void RevertAll_LeavesAppliedWithoutBackupAlone()
        {
            _changes["c-id"].Value = "0"; // already at the applied value before OpTicX; no saved original
            Assert.Equal(0, Run(out _, "--revert-all"));
            Assert.Equal("0", _changes["c-id"].Value);
            Assert.Equal(0, _changes["c-id"].Writes);
        }

        private void SetSession(string profile)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_ctx.SessionFile));
            File.WriteAllText(_ctx.SessionFile, profile);
        }

        [Fact] public void ApplyGroup_SkipsWhenProfileNotPrepared()
        {
            Assert.Equal(0, Run(out var output, "--apply-group", "g2", "--profile", "competitivo"));
            Assert.Contains("skip | group g2 | profile competitivo not prepared", output);
            Assert.Equal(0, _changes["c-id"].Writes);
            SetSession("competitivo");
            Assert.Equal(0, Run(out output, "--apply-group", "g1", "--profile", "seguro"));
            Assert.Contains("skip | group g1 | profile seguro not prepared", output);
            Assert.Equal(0, _changes["b-id"].Writes);
        }

        [Fact] public void ApplyGroup_AppliesAfterPrepareSameProfile()
        {
            Assert.Equal(0, Run(out _, "--prepare", "--profile", "seguro"));
            Assert.Equal(0, Run(out _, "--apply-group", "g1", "--profile", "seguro"));
            Assert.Equal("0", _changes["b-id"].Value);
        }

        [Fact] public void Begin_ClearsStaleSession()
        {
            SetSession("hardcore");
            Assert.Equal(0, Run(out _, "--begin"));
            Assert.Equal(0, Run(out var output, "--apply-group", "g1", "--profile", "hardcore"));
            Assert.Contains("not prepared", output);
            Assert.Equal(0, _changes["a-id"].Writes);
        }

        const string RunOnceKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce";

        private FakeRegistry ArmFinish(string profile = "competitivo")
        {
            var reg = new FakeRegistry();
            var root = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            _ctx.NotesText = OpTicX.Engine.Install.InstallNotesText.Load(Path.Combine(root.FullName, "catalog-notes", "install-notes.yml"));
            _ctx.DesktopDir = Path.Combine(_dir, "desktop");
            Directory.CreateDirectory(_ctx.DesktopDir);
            _ctx.Registry = reg;
            _ctx.BootGuardFile = Path.Combine(_dir, "boot-guard.txt");
            new OpTicX.Engine.Install.BootGuardResult { Menu = OpTicX.Engine.Install.BootOutcome.Ok, Recovery = OpTicX.Engine.Install.BootOutcome.Ok }.Save(_ctx.BootGuardFile);
            Directory.CreateDirectory(Path.GetDirectoryName(_ctx.ProfileFile));
            File.WriteAllText(_ctx.ProfileFile, profile);
            SetSession(profile);
            return reg;
        }

        OpTicX.Engine.Wallpaper.WallpaperStore ArmWallpaper(FakeRegistry reg, bool works = true)
        {
            var src = Path.Combine(_dir, "app-wallpaper");
            Directory.CreateDirectory(src);
            foreach (var s in OpTicX.Engine.Wallpaper.WallpaperStore.Sizes) File.WriteAllText(Path.Combine(src, OpTicX.Engine.Wallpaper.WallpaperStore.FileName(s.W, s.H)), "w");
            reg.SetValue(OpTicX.Engine.Wallpaper.WallpaperStore.DesktopKey, "WallPaper", "", Microsoft.Win32.RegistryValueKind.String);
            _ctx.WallpaperSource = src;
            _ctx.WelcomeFile = Path.Combine(_dir, "user", "welcome.txt");
            return _ctx.Wallpaper = new OpTicX.Engine.Wallpaper.WallpaperStore(reg, new FakeDesktopWallpaper(reg) { Works = works }, Path.Combine(_dir, "user"), null);
        }

        string Welcome() => File.ReadAllText(_ctx.WelcomeFile);

        [Fact] public void Finish_WithWallpaperChoice_AppliesAndNotes()
        {
            var reg = ArmFinish();
            var store = ArmWallpaper(reg);
            Assert.True(Cli.ValidateArgs(new[] { "--want-wallpaper" }));
            Assert.Equal(0, Run(out _, "--want-wallpaper"));
            Assert.False(Cli.SkipsUnprepared(new[] { "--apply-group", "g", "--profile", "competitivo" }, _ctx.SessionFile, TextWriter.Null, null)); // first line still the profile
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            Assert.True(store.IsOursActive);
            Assert.Contains("Se puso el fondo de OpTicX", File.ReadAllText(Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt")));
            Assert.Contains("wallpaper=applied", Welcome());
            Assert.Contains("profile=competitivo", Welcome());
            Assert.Contains("boot=ok", Welcome());
        }

        [Fact] public void WantWallpaper_WithoutSession_StillApplied_AndGroupsStaySkipped()
        {
            var reg = ArmFinish();
            var store = ArmWallpaper(reg);
            File.Delete(_ctx.SessionFile); // e.g. Hardcore left unconfirmed
            Assert.False(Cli.ValidateArgs(new[] { "--want-wallpaper", "x" }));
            Assert.Equal(0, Run(out _, "--want-wallpaper"));
            Assert.True(Cli.SkipsUnprepared(new[] { "--apply-group", "g", "--profile", "competitivo" }, _ctx.SessionFile, TextWriter.Null, null));
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            Assert.True(store.IsOursActive);
            Assert.Contains("wallpaper=applied", Welcome());
        }

        [Fact] public void Finish_WithoutChoice_LeavesWallpaper()
        {
            var reg = ArmFinish();
            var store = ArmWallpaper(reg);
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            Assert.False(store.IsOursActive);
            Assert.Contains("wallpaper=declined", Welcome());
        }

        [Fact] public void Finish_WallpaperFails_StillFinishes_AndSaysSo()
        {
            var reg = ArmFinish();
            ArmWallpaper(reg, works: false);
            Run(out _, "--want-wallpaper");
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            Assert.Contains("No se pudo poner el fondo", File.ReadAllText(Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt")));
            Assert.Contains("wallpaper=failed", Welcome());
        }

        [Fact] public void RevertAll_RestoresPreviousWallpaper()
        {
            var reg = ArmFinish();
            var store = ArmWallpaper(reg);
            store.Apply(_ctx.WallpaperSource);
            Assert.Equal(0, Run(out _, "--revert-all"));
            Assert.False(store.IsOursActive);
            Assert.False(store.HasBackup);
        }

        [Fact] public void Finish_WritesNotesToDesktop_AndRunOnce()
        {
            var reg = ArmFinish();
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            var path = Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt");
            Assert.True(File.Exists(path));
            Assert.Equal("notepad.exe \"" + path + "\"", reg.Values[FakeRegistry.K(RunOnceKey, "OpTicXNotes")]);
            Assert.False(File.Exists(_ctx.BootGuardFile));
            Assert.False(File.Exists(_ctx.SessionFile));
        }

        [Fact] public void Finish_LangEn_WritesEnglishFile()
        {
            ArmFinish();
            Assert.Equal(0, Run(out _, "--finish", "--lang", "en"));
            Assert.True(File.Exists(Path.Combine(_ctx.DesktopDir, "OpTicX notes.txt")));
            Assert.False(File.Exists(Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt")));
        }

        [Fact] public void Finish_NoLang_UsesUiCultureFallback()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentUICulture;
            try
            {
                ArmFinish();
                System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("es-ES");
                Assert.Equal(0, Run(out _, "--finish"));
                Assert.True(File.Exists(Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt")));
                System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
                Assert.Equal(0, Run(out _, "--finish"));
                Assert.True(File.Exists(Path.Combine(_ctx.DesktopDir, "OpTicX notes.txt")));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentUICulture = saved; }
        }

        [Fact] public void Finish_DesktopLocked_Returns1_AndStillDeletesSession()
        {
            ArmFinish();
            using (new FileStream(Path.Combine(_ctx.DesktopDir, "Notas de OpTicX.txt"), FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Assert.Equal(1, Run(out var output, "--finish", "--lang", "es"));
                Assert.Contains("ERROR", output);
            }
            Assert.False(File.Exists(_ctx.SessionFile));
        }

        [Fact] public void Finish_ValidateArgs()
        {
            Assert.True(Cli.ValidateArgs(new[] { "--finish" }));
            Assert.True(Cli.ValidateArgs(new[] { "--finish", "--lang", "es" }));
            Assert.True(Cli.ValidateArgs(new[] { "--finish", "--lang", "en" }));
            Assert.False(Cli.ValidateArgs(new[] { "--finish", "--lang", "fr" }));
        }

        [Fact] public void Finish_DeletesSession()
        {
            ArmFinish("seguro");
            Assert.Equal(0, Run(out _, "--finish"));
            Assert.False(File.Exists(_ctx.SessionFile));
        }

        [Fact] public void RevertAll_AlsoRevertsPowerScreenBackups()
        {
            const string sub = "54533251-82be-4824-96c1-47b60b740d00", set = "893dee8e-2bef-41e0-89c6-b55d0929964c";
            var change = new PowerSettingChange(new PowerSettingSpec { Subgroup = sub, Setting = set, Mode = "ac" }, _cmd);
            _cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000007 0x00000007" };
            _ctx.Engine.SetValue(change, "100", "test");
            Assert.Single(_ctx.Engine.SavedKeys(Scope.Machine, "power-setting:"));
            _cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000064 0x00000064" }; // now at 100
            _cmd.Calls.Clear();
            Assert.Equal(0, Run(out _, "--revert-all"));
            Assert.Contains(_cmd.Calls, c => c.Value == "/setacvalueindex SCHEME_CURRENT " + sub + " " + set + " 7");
            Assert.Empty(_ctx.Engine.SavedKeys(Scope.Machine, "power-setting:"));
        }

        class OrderChange : FakeChange
        {
            readonly Action onWrite;
            public OrderChange(Action onWrite) : base("a", "1", "0", "1") { this.onWrite = onWrite; }
            public override void Write(string value) { onWrite(); base.Write(value); }
        }

        // Power screen values go back into the plan that was active when they were saved, before
        // opticx-power-plan (a catalog tweak) switches the active plan back.
        [Fact] public void RevertAll_PowerScreenBackupsBeforeCatalogTweaks()
        {
            const string sub = "54533251-82be-4824-96c1-47b60b740d00", set = "893dee8e-2bef-41e0-89c6-b55d0929964c";
            int? callsAtTweakRevert = null;
            _changes["a-id"] = new OrderChange(() => callsAtTweakRevert = callsAtTweakRevert ?? _cmd.Calls.Count);
            _ctx.Engine.Apply(_ctx.Catalog.Tweaks[1]); // a-id, saves its original
            callsAtTweakRevert = null;
            var change = new PowerSettingChange(new PowerSettingSpec { Subgroup = sub, Setting = set, Mode = "ac" }, _cmd);
            _cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000007 0x00000007" };
            _ctx.Engine.SetValue(change, "100", "test");
            _cmd.Default = new CommandResult { ExitCode = 0, Output = "0x00000064 0x00000064" };
            _cmd.Calls.Clear();
            Assert.Equal(0, Run(out _, "--revert-all"));
            var powerIndex = _cmd.Calls.FindIndex(c => c.Value.StartsWith("/setacvalueindex SCHEME_CURRENT " + sub + " " + set + " 7"));
            Assert.True(powerIndex >= 0);
            Assert.NotNull(callsAtTweakRevert);
            Assert.True(powerIndex < callsAtTweakRevert, "power screen value reverted after the catalog tweaks");
        }

        [Fact] public void UnknownArgs_Returns2()
        {
            Assert.Equal(2, Run(out var output, "--nope"));
            Assert.Contains("Usage", output);
            Assert.Equal(2, Run(out _));
            Assert.Equal(2, Run(out _, "--apply-group", "g1"));
        }

        [Fact] public void InvalidCatalog_Returns3_AndAppliesNothing()
        {
            _ctx.Catalog.Tweaks[0].Group = null;
            Assert.Equal(3, Run(out var output, "--apply-group", "g2", "--profile", "seguro"));
            Assert.Contains("ERROR:", output);
            Assert.All(_changes.Values, c => Assert.Equal(0, c.Writes));
        }

        [Fact] public void EmptyCatalog_Returns3()
        {
            _ctx.Catalog = new Catalog.Catalog();
            Assert.Equal(3, Run(out _, "--detect"));
        }

        [Theory]
        [InlineData("--apply-group", "g1", "--profile", "nope")]
        [InlineData("--prepare", "--profile", "nope")]
        [InlineData("--prepare")]
        [InlineData("--apply-group", "--profile", "seguro")]
        [InlineData("--prepare", "--profile", "--detect")]
        public void BadArgs_Return2(params string[] args)
        {
            Assert.Equal(2, Run(out _, args));
            Assert.All(_changes.Values, c => Assert.Equal(0, c.Writes));
            Assert.Empty(_restoreCalls);
        }

        [Fact] public void ApplyGroup_UnknownGroup_Returns2()
        {
            SetSession("seguro");
            Assert.Equal(2, Run(out var output, "--apply-group", "zzz", "--profile", "seguro"));
            Assert.Contains("ERROR: unknown group zzz", output);
        }

        [Fact] public void Detect_OneThrows_PrintsErrorContinuesReturns1()
        {
            _ctx.Engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m2.json"), Path.Combine(_dir, "u2.json")),
                t => { if (t.Id == "a-id") throw new InvalidOperationException("boom"); return new IChange[] { _changes[t.Id] }; },
                t => true, _log.Add);
            Assert.Equal(1, Run(out var output, "--detect"));
            Assert.Contains("a-id\tERROR: boom", output);
            Assert.Contains("b-id\tNotApplied", output);
        }

        [Fact] public void Prepare_ProfileFileUnwritable_Returns1()
        {
            File.WriteAllText(Path.Combine(_dir, "blocker"), "x");
            _ctx.ProfileFile = Path.Combine(_dir, "blocker", "profile.txt");
            Assert.Equal(1, Run(out var output, "--prepare", "--profile", "seguro"));
            Assert.Contains("ERROR:", output);
        }

        [Fact] public void Prepare_Failing_LeavesNoSession()
        {
            SetSession("hardcore"); // an earlier prepare in the same run
            File.WriteAllText(Path.Combine(_dir, "blocker"), "x");
            _ctx.ProfileFile = Path.Combine(_dir, "blocker", "profile.txt");
            Assert.Equal(1, Run(out _, "--prepare", "--profile", "seguro"));
            Assert.False(File.Exists(_ctx.SessionFile));
        }

        [Fact] public void Prepare_EnsuresProfileFolder_AndFailsWhenUnsafe()
        {
            _ctx.SessionFile = Path.Combine(Path.GetDirectoryName(_ctx.ProfileFile), "playbook-session.txt");
            var seen = new List<string>();
            _ctx.EnsureDataDir = d => { seen.Add(d); Directory.CreateDirectory(d); };
            Assert.Equal(0, Run(out _, "--prepare", "--profile", "seguro"));
            Assert.Equal(Path.GetDirectoryName(_ctx.ProfileFile), seen[0]);

            File.Delete(_ctx.ProfileFile);
            _ctx.EnsureDataDir = d => throw new UnauthorizedAccessException("unsafe folder");
            Assert.Equal(1, Run(out var output, "--prepare", "--profile", "seguro"));
            Assert.Contains("ERROR: unsafe folder", output);
            Assert.False(File.Exists(_ctx.ProfileFile));
        }

        [Fact] public void FileLog_ReplacesNewlinesWithSpaces()
        {
            var path = Path.Combine(_dir, "logs4", "log.txt");
            new FileLog(path).Write("error | t | line1\r\nline2\nline3\r");
            var text = File.ReadAllText(path);
            Assert.EndsWith("| error | t | line1  line2 line3 " + Environment.NewLine, text);
            Assert.Single(text.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries));
        }

        [Theory]
        [InlineData("--detect", "--catalog")]
        [InlineData("--detect", "--catalog", "--revert-all")]
        [InlineData("--catalog")]
        public void CatalogWithoutValue_Returns2(params string[] args)
        {
            Assert.False(Cli.ValidateArgs(args));
            Assert.Equal(2, Run(out var output, args));
            Assert.Contains("Usage", output);
        }

        [Fact] public void Install_ReportsFailureWithExit1()
        {
            var file = Path.Combine(_dir, "not-a-dir");
            File.WriteAllText(file, "x");
            _ctx.Installer = new OpTicX.Engine.Install.Installer(new FakeRegistry(), new FakeShortcuts(), file, _dir, _dir, d => { });
            Assert.True(Cli.ValidateArgs(new[] { "--install" }));
            Assert.Equal(1, Run(out var output, "--install"));
            Assert.Contains("ERROR:", output);
        }

        [Fact] public void Usage_DocumentsExitCodes()
        {
            Run(out var output, "--nope");
            Assert.Contains("0 ok", output);
            Assert.Contains("1 some tweaks failed", output);
            Assert.Contains("2 usage error", output);
            Assert.Contains("3 invalid catalog or unexpected error", output);
        }

        [Fact] public void FileLog_UsesEnsureDir()
        {
            var seen = new List<string>();
            var path = Path.Combine(_dir, "logs2", "log.txt");
            new FileLog(path, d => { seen.Add(d); Directory.CreateDirectory(d); }).Write("x");
            Assert.Equal(new[] { Path.Combine(_dir, "logs2") }, seen);
            Assert.Throws<UnauthorizedAccessException>(() => new FileLog(Path.Combine(_dir, "logs3", "log.txt"), d => throw new UnauthorizedAccessException("no")).Write("x"));
        }

        [Fact] public void FileLog_PrefixesTimestampAndCreatesFolder()
        {
            var path = Path.Combine(_dir, "logs", "log.txt");
            new FileLog(path).Write("hello");
            Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d \| hello" + Environment.NewLine + "$", File.ReadAllText(path));
        }

        // --- ProfileReapply (important update) ---
        class ThrowingChange : FakeChange
        {
            public ThrowingChange() : base("a", "1", "0", "1") { } // not at the applied value, so the re-apply must write
            public override void Write(string value) => throw new InvalidOperationException("boom");
        }

        string Marker => Path.Combine(_dir, "data", "reapplied.txt");
        void Profile(string text) { Directory.CreateDirectory(Path.GetDirectoryName(_ctx.ProfileFile)); File.WriteAllText(_ctx.ProfileFile, text); }

        [Fact] public void IsDue_NoProfileFile_False() => Assert.False(ProfileReapply.IsDue(_ctx.ProfileFile, Marker, new Version(0, 6, 4)));

        [Fact] public void IsDue_EmptyProfile_False() { Profile("  "); Assert.False(ProfileReapply.IsDue(_ctx.ProfileFile, Marker, new Version(0, 6, 4))); }

        [Theory]
        [InlineData(null, true)]
        [InlineData("0.6.3", true)]
        [InlineData("0.6.4", false)]
        [InlineData("0.7.0", false)]
        [InlineData("x", true)]
        public void IsDue_ByMarker(string marker, bool due)
        {
            Profile("competitivo");
            if (marker != null) { Directory.CreateDirectory(Path.GetDirectoryName(Marker)); File.WriteAllText(Marker, marker); }
            Assert.Equal(due, ProfileReapply.IsDue(_ctx.ProfileFile, Marker, new Version(0, 6, 4)));
        }

        [Fact] public void ApplyAdded_AppliesOnlyNewOnes_RestartsOnlyWhenSomethingApplied()
        {
            _ctx.ReapplyFile = Marker;
            var r = ProfileReapply.ApplyAdded(_ctx, new[] { "a-id" }, "competitivo", new Version(0, 9, 7), "msg");
            Assert.Equal(1, r.Applied);
            Assert.Equal("0", _changes["a-id"].Value);
            Assert.Equal("1", _changes["b-id"].Value); // not new: left alone
            Assert.True(r.RestartRequested);
            _cmd.Calls.Clear();
            var again = ProfileReapply.ApplyAdded(_ctx, new[] { "a-id" }, "competitivo", new Version(0, 9, 7), "msg"); // already on
            Assert.Equal(0, again.Applied);
            Assert.DoesNotContain(_cmd.Calls, c => c.Key == "shutdown.exe");
        }

        [Fact] public void Reapply_OnlyTweaksWithOriginals_RunsGuard_MarksThenRestarts()
        {
            Profile("competitivo");
            _ctx.ReapplyFile = Marker;
            _ctx.Engine.Apply(_ctx.Catalog.Tweaks.First(t => t.Id == "a-id"));
            _changes["a-id"].Value = "1"; // Windows put it back: the re-apply writes it again
            var r = ProfileReapply.Run(_ctx, new Version(0, 6, 4), "msg");
            Assert.Equal(1, r.Applied);
            Assert.Empty(r.Errors);
            Assert.Equal("0", _changes["a-id"].Value);
            Assert.Equal("1", _changes["b-id"].Value); // never applied by the user: left alone
            Assert.Contains(_cmd.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
            Assert.Contains(_cmd.Calls, c => c.Key == "shutdown.exe" && c.Value == "/r /t 10 /c \"msg\"");
            Assert.True(r.RestartRequested);
            Assert.Equal("0.6.4", File.ReadAllText(Marker).Trim());
            var e = _ctx.Activity.ReadLast(1).Single();
            Assert.Equal(ActivityKind.ProfileChange, e.Kind);
            Assert.Equal("competitivo", e.Target);
        }

        [Fact] public void Reapply_ApplyThrows_StillMarksAndRestarts()
        {
            Profile("competitivo");
            _ctx.ReapplyFile = Marker;
            _ctx.Engine.Apply(_ctx.Catalog.Tweaks.First(t => t.Id == "a-id"));
            _changes["a-id"] = new ThrowingChange();
            var r = ProfileReapply.Run(_ctx, new Version(0, 6, 4), "msg");
            Assert.NotEmpty(r.Errors);
            Assert.True(r.RestartRequested);
            Assert.Equal("0.6.4", File.ReadAllText(Marker).Trim());
        }

        [Fact] public void Finish_MarksCurrentVersion()
        {
            _ctx.ReapplyFile = Marker;
            ArmFinish("competitivo");
            Assert.Equal(0, Run(out _, "--finish", "--lang", "es"));
            Assert.Equal(typeof(ProfileReapply).Assembly.GetName().Version.ToString(3), File.ReadAllText(Marker).Trim());
        }
    }
}
