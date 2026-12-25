using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class UpdateInstallerTests : IDisposable
    {
        static readonly (string PrivateXml, string PublicXml) Key = UpdateSignature.NewKey();
        static readonly (string PrivateXml, string PublicXml) Other = UpdateSignature.NewKey();
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-stage-" + Guid.NewGuid().ToString("N"));
        readonly FakeUpdateSource _src = new FakeUpdateSource();
        readonly AvailableUpdate _u = new AvailableUpdate { Version = new Version(0, 3, 0), ZipName = "OpTicX-0.3.0.zip", ZipUrl = "z", ManifestUrl = "m", SigUrl = "s" };

        public UpdateInstallerTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        string Root => Path.Combine(_dir, "updates");
        string VersionDir => Path.Combine(Root, "0.3.0");

        static byte[] Zip(params string[] names)
        {
            using (var ms = new MemoryStream())
            {
                using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                    foreach (var n in names) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(n);
                return ms.ToArray();
            }
        }

        static string Hex(byte[] b)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create()) return string.Concat(Array.ConvertAll(sha.ComputeHash(b), x => x.ToString("x2")));
        }

        void Publish(byte[] zip = null, string version = "0.3.0", string sha = null, string signWith = null)
        {
            zip = zip ?? Zip("OpTicXoptimizer.exe", "OpTicX.Cli.exe", "catalog/a.yml");
            var m = new UpdateManifest { Version = version, Zip = "OpTicX-" + version + ".zip", Sha256 = sha ?? Hex(zip) }.ToJson();
            _src.Files["m"] = m;
            _src.Files["s"] = Encoding.ASCII.GetBytes(UpdateSignature.Sign(m, signWith ?? Key.PrivateXml));
            _src.Files["z"] = zip;
        }

        string Stage() => new UpdateInstaller(_src, Root, new[] { Key.PublicXml }).Stage(_u);

        UpdateRejectedException Rejected()
        {
            var e = Assert.Throws<UpdateRejectedException>(() => Stage());
            Assert.False(Directory.Exists(VersionDir));
            return e;
        }

        [Fact] public void Good_StagesFiles()
        {
            Publish();
            var staging = Stage();
            Assert.True(File.Exists(Path.Combine(staging, "catalog", "a.yml")));
            Assert.True(File.Exists(Path.Combine(staging, "OpTicX.Cli.exe")));
        }

        [Fact] public void Stage_RemovesOlderVersionFolders()
        {
            Directory.CreateDirectory(Path.Combine(Root, "0.2.9", "runner"));
            Publish();
            Stage();
            Assert.Equal(new[] { VersionDir }, Directory.GetDirectories(Root));
        }

        [Fact] public void CleanOld_RemovesUpdatesAndOldInstall_ButKeepsOldWhenTheNewIsMissing()
        {
            var install = Path.Combine(_dir, "app");
            Directory.CreateDirectory(Path.Combine(Root, "0.2.9", "runner"));
            Directory.CreateDirectory(install + ".old");
            UpdateInstaller.CleanOld(Root, install);
            Assert.Empty(Directory.GetDirectories(Root));
            Assert.True(Directory.Exists(install + ".old")); // no new exe yet: the old copy is the only good one

            Directory.CreateDirectory(install);
            File.WriteAllText(Path.Combine(install, "OpTicXoptimizer.exe"), "x");
            UpdateInstaller.CleanOld(Root, install);
            Assert.False(Directory.Exists(install + ".old"));
        }

        [Fact] public void Stage_SecuresUpdatesFolderFirst()
        {
            Publish();
            var secured = new List<string>();
            new UpdateInstaller(_src, Root, new[] { Key.PublicXml }, secured.Add).Stage(_u);
            Assert.Equal(new[] { _dir, Root }, secured);
        }

        [Fact] public void WrongKey_RejectedSignature() { Publish(signWith: Other.PrivateXml); Assert.Equal("signature", Rejected().Reason); }

        [Fact] public void TamperedManifest_RejectedSignature()
        {
            Publish();
            _src.Files["m"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(_src.Files["m"]).Replace("0.3.0", "0.3.1"));
            Assert.Equal("signature", Rejected().Reason);
        }

        [Fact] public void SwappedZip_RejectedHash()
        {
            Publish();
            _src.Files["z"] = Zip("OpTicXoptimizer.exe", "OpTicX.Cli.exe", "evil.txt");
            Assert.Equal("hash", Rejected().Reason);
        }

        [Fact] public void ManifestForOtherVersion_RejectedVersion() { Publish(version: "0.2.9"); Assert.Equal("version", Rejected().Reason); }

        [Fact] public void UnsafeZip_RejectedZip() { Publish(Zip("OpTicXoptimizer.exe", "OpTicX.Cli.exe", "../evil.txt")); Assert.Equal("zip", Rejected().Reason); }

        [Fact] public void ZipWithoutCli_RejectedZip() { Publish(Zip("OpTicXoptimizer.exe")); Assert.Equal("zip", Rejected().Reason); }
    }

    public class SelfUpdateTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-self-" + Guid.NewGuid().ToString("N"));
        readonly List<string> _launched = new List<string>();
        int _slept;

        public SelfUpdateTests()
        {
            Directory.CreateDirectory(Install);
            File.WriteAllText(Path.Combine(Install, "OpTicXoptimizer.exe"), "old");
            Directory.CreateDirectory(Staging);
            File.WriteAllText(Path.Combine(Staging, "OpTicXoptimizer.exe"), "new");
        }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        string Install => Path.Combine(_dir, "OpTicXoptimizer");
        string Staging => Path.Combine(_dir, "updates", "0.3.0", "staging");
        string Content => File.ReadAllText(Path.Combine(Install, "OpTicXoptimizer.exe"));

        SelfUpdate Make(Action<string> install, Func<bool> running = null) =>
            new SelfUpdate(Install, Path.Combine(_dir, "updates"), install, running ?? (() => false), (exe, arg) => _launched.Add(arg), ms => _slept += ms);

        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        }

        [Fact] public void Success_SwapsAndRelaunchesNew()
        {
            Assert.Equal(0, Make(s => Copy(s, Install)).Run(Staging));
            Assert.Equal("new", Content);
            Assert.False(Directory.Exists(Install + ".old"));
            Assert.False(Directory.Exists(Path.Combine(_dir, "updates", "0.3.0")));
            Assert.Equal(new[] { SelfUpdate.AfterUpdateArg }, _launched);
        }

        // What the user moved in the previous version is there in the next one: same originals, same notes, still on.
        [Theory, InlineData(false), InlineData(true)]
        public void Options_stay_after_an_update(bool installFails)
        {
            var reg = new Fakes.FakeRegistry(); var data = Path.Combine(_dir, "data");
            var on = new Fakes.FakeChange("a", "0", "1", "0"); var off = new Fakes.FakeChange("b", "0", "1", "0");
            var ta = new OpTicX.Engine.Catalog.TweakDefinition { Id = "a", Type = "toggle", Category = "system" }; var tb = new OpTicX.Engine.Catalog.TweakDefinition { Id = "b", Type = "toggle", Category = "system" };
            OpTicX.Engine.Engine.TweakEngine Open() => new OpTicX.Engine.Engine.TweakEngine(new OpTicX.Engine.Backup.BackupStore(Path.Combine(data, "m.json"), Path.Combine(data, "u.json")),
                t => new OpTicX.Engine.Changes.IChange[] { t.Id == "a" ? on : off }, t => true, _ => { }, () => false)
                { Kept = new OpTicX.Engine.Backup.KeptValues(new OpTicX.Engine.Backup.BackupStore(Path.Combine(data, "km.json"), Path.Combine(data, "ku.json")), reg) };
            var before = Open(); before.Apply(ta); before.Apply(tb); before.Revert(tb);
            var options = new OpTicX.App.Infrastructure.AppOptions(Path.Combine(data, "app.txt")) { Theme = "neon", CloseToTray = true };
            var files = Snapshot(data);

            var installer = new OpTicX.Engine.Install.Installer(reg, new Fakes.FakeShortcuts(), Install, Path.Combine(_dir, "menu"), Path.Combine(_dir, "desk"), _ => { });
            Assert.Equal(installFails ? 1 : 0, Make(s => { if (installFails) throw new IOException("disk"); installer.Install(s); }).Run(Staging));

            Assert.Equal(files, Snapshot(data));
            var after = Open();
            Assert.Equal(OpTicX.Engine.Engine.TweakState.Applied, after.Detect(ta)); Assert.Equal(OpTicX.Engine.Engine.TweakState.NotApplied, after.Detect(tb));
            on.Value = off.Value = "0"; // Windows undoes both: only the one the user had on is noticed
            Assert.True(after.Look(ta).Known); Assert.False(after.Look(tb).Undone);
            on.Value = "1"; after.Revert(ta); Assert.Equal("0", on.Value); // and it can still be undone
            var again = new OpTicX.App.Infrastructure.AppOptions(Path.Combine(data, "app.txt")); Assert.Equal("neon", again.Theme); Assert.True(again.CloseToTray);
        }
        static string Snapshot(string dir) => string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => Path.GetFileName(f) + ":" + Convert.ToBase64String(File.ReadAllBytes(f))));

        [Fact] public void Everything_the_user_chose_is_kept_outside_the_folder_an_update_replaces()
        {
            var target = OpTicX.Engine.Install.Installer.CreateDefault().TargetDir.TrimEnd('\\') + "\\";
            foreach (var p in new[] { global::OpTicX.Engine.Engine.CliContext.DataDir, OpTicX.App.Infrastructure.AppOptions.DefaultFile, OpTicX.Engine.Wallpaper.WallpaperStore.DefaultUserDir, OpTicX.Engine.Drivers.DriverCleaner.DefaultBackupRoot })
                Assert.False((Path.GetFullPath(p) + "\\").StartsWith(target, StringComparison.OrdinalIgnoreCase), p);
        }

        // An option that disappears could no longer be seen or undone by whoever had it on. New ones go at the end of the file.
        [Fact] public void No_published_option_disappears()
        {
            var root = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "Directory.Build.props"))) root = root.Parent;
            var now = new HashSet<string>(OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog")).Tweaks.Select(t => t.Id));
            var gone = File.ReadAllLines(Path.Combine(root.FullName, "tests", "OpTicX.Engine.Tests", "published-options.txt")).Where(l => l.Length > 0 && !now.Contains(l));
            Assert.Empty(gone);
        }

        [Fact] public void InstallFails_RestoresOld()
        {
            Assert.Equal(1, Make(s => { Directory.CreateDirectory(Install); File.WriteAllText(Path.Combine(Install, "half"), "x"); throw new IOException("disk"); }).Run(Staging));
            Assert.Equal("old", Content);
            Assert.False(File.Exists(Path.Combine(Install, "half")));
            Assert.False(Directory.Exists(Install + ".old"));
            Assert.Equal(new[] { SelfUpdate.FailedArg }, _launched);
        }

        [Fact] public void AppStillRunning_AbortsUntouched()
        {
            var installed = false;
            Assert.Equal(2, Make(s => installed = true, () => true).Run(Staging));
            Assert.False(installed);
            Assert.Equal("old", Content);
            Assert.True(_slept >= SelfUpdate.WaitMs);
            Assert.Empty(_launched); // the old app is still open: no second instance
        }

        [Fact] public void AnotherCopyOpen_GivesTheAppBack()
        {
            Assert.Equal(2, new SelfUpdate(Install, Path.Combine(_dir, "updates"), s => { }, () => true, (exe, arg) => _launched.Add(arg), ms => _slept += ms, null, () => false).Run(Staging));
            Assert.Equal(new[] { SelfUpdate.FailedArg }, _launched);
            Assert.Equal("old", Content);
        }

        [Fact] public void NothingInstalled_IsAFirstInstall()
        {
            Directory.Delete(Install, true);
            Assert.Equal(0, Make(s => Copy(s, Install)).Run(Staging));
            Assert.Equal("new", Content);
            Assert.Equal(new[] { SelfUpdate.AfterUpdateArg }, _launched);
        }

        SelfUpdate Zip() => new SelfUpdate(Install, Path.Combine(_dir, "updates"), s => throw new InvalidOperationException("not installed"), () => false, (exe, arg) => _launched.Add(arg), ms => _slept += ms, null, null, true);

        // Unpacked straight into Downloads: everything else in the folder is the user's.
        [Fact] public void Zip_UpdatesOnlyItsOwnFiles()
        {
            void Put(string dir, string file, string text) { var f = Path.Combine(dir, file); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, text); }
            Put(Install, "foto.jpg", "mine"); Put(Install, @"viaje\nota.txt", "mine"); Put(Install, @"catalog\gone.yml", "x"); Put(Install, @"catalog\mine.txt", "mine"); Put(Install, @"catalog\a.yml", "1"); Put(Staging, @"catalog\a.yml", "2");
            Assert.Equal(0, Zip().Run(Staging));
            Assert.Equal("new", Content);
            Assert.Equal("2", File.ReadAllText(Path.Combine(Install, "catalog", "a.yml")));
            Assert.False(File.Exists(Path.Combine(Install, "catalog", "gone.yml")));
            foreach (var f in new[] { "foto.jpg", @"viaje\nota.txt", @"catalog\mine.txt" }) Assert.Equal("mine", File.ReadAllText(Path.Combine(Install, f)));
            Assert.False(Directory.Exists(Install + ".old"));
            Assert.Equal(new[] { SelfUpdate.AfterUpdateArg }, _launched);
        }

        [Fact] public void Zip_CopyFails_PutsTheOldFilesBack()
        {
            File.WriteAllText(Path.Combine(Install, "foto.jpg"), "mine");
            File.WriteAllText(Path.Combine(Staging, "added.dll"), "new"); File.WriteAllText(Path.Combine(Staging, "z.dll"), "new");
            Directory.CreateDirectory(Path.Combine(Install, "z.dll")); // a folder where a file must go: the copy stops halfway
            Assert.Equal(1, Zip().Run(Staging));
            Assert.Equal("old", Content);
            Assert.False(File.Exists(Path.Combine(Install, "added.dll")));
            Assert.Equal("mine", File.ReadAllText(Path.Combine(Install, "foto.jpg")));
            Assert.Equal(new[] { SelfUpdate.FailedArg }, _launched);
        }

        [Fact] public void StagingOutsideUpdatesFolder_Refused()
        {
            var other = Path.Combine(_dir, "elsewhere", "staging");
            Directory.CreateDirectory(other);
            var installed = false;
            Assert.Equal(2, Make(s => installed = true).Run(other));
            Assert.False(installed);
            Assert.True(Directory.Exists(Path.Combine(_dir, "elsewhere")));
        }

        [Fact] public void Recover_PutsOldBack_WhenSwapWasCutShort()
        {
            Directory.Move(Install, Install + ".old");
            Directory.CreateDirectory(Install); // partial copy, no exe
            Make(s => { }).Recover();
            Assert.Equal("old", Content);
            Assert.False(Directory.Exists(Install + ".old"));
        }

        [Fact] public void InstallFails_RestoreRetriesAfterTransientLock()
        {
            var lockFile = Path.Combine(Install, "locked");
            FileStream held = null;
            var su = new SelfUpdate(Install, Path.Combine(_dir, "updates"),
                s => { Directory.CreateDirectory(Install); held = File.Create(lockFile); throw new IOException("disk"); },
                () => false, (exe, arg) => _launched.Add(arg), ms => { _slept += ms; held?.Dispose(); held = null; });
            Assert.Equal(1, su.Run(Staging));
            Assert.Equal("old", Content);
            Assert.Equal(new[] { SelfUpdate.FailedArg }, _launched);
        }

        [Fact] public void PrepareRunner_CopiesCliAndDllsBesideStaging()
        {
            File.WriteAllText(Path.Combine(Staging, "OpTicX.Cli.exe"), "cli");
            File.WriteAllText(Path.Combine(Staging, "OpTicX.Engine.dll"), "dll");
            var exe = UpdateInstaller.PrepareRunner(Staging);
            Assert.Equal(Path.Combine(_dir, "updates", "0.3.0", "runner", "OpTicX.Cli.exe"), exe);
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(exe), "OpTicX.Engine.dll")));
            Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(exe), "OpTicXoptimizer.exe")));
        }

        [Fact] public void CliArgs_SelfUpdate()
        {
            Assert.True(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--self-update", @"C:\x", "--wait", "12" }));
            Assert.True(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--self-update", @"C:\x", "--wait", "12", "--dir", @"C:\y" }));
            Assert.False(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--self-update", @"C:\x", "--wait", "12", "--dir" }));
            Assert.False(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--self-update", @"C:\x" }));
            Assert.False(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--self-update", @"C:\x", "--wait", "abc" }));
        }

        [Fact] public void AppClosesWhileWaiting_Proceeds()
        {
            var calls = 0;
            Assert.Equal(0, Make(s => Copy(s, Install), () => ++calls < 3).Run(Staging));
            Assert.Equal("new", Content);
        }
    }
}
