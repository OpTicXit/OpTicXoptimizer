using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
