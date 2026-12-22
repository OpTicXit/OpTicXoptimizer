using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpTicX.Build;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Install;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // The key change: one release that both 0.9.9 (first key, update.json.sig) and this app (second key, update.json.sig2) accept.
    public class ReleaseSigningTests : IDisposable
    {
        static readonly (string PrivateXml, string PublicXml) Old = UpdateSignature.NewKey(), New = UpdateSignature.NewKey(), Other = UpdateSignature.NewKey();
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-sign-" + Guid.NewGuid().ToString("N"));
        string Rel => Path.Combine(_dir, "rel");
        public ReleaseSigningTests() => Directory.CreateDirectory(Rel);
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        string KeyFile(string name, string xml) { var f = Path.Combine(_dir, name); File.WriteAllText(f, xml); return f; }

        int Make(string version = "0.9.10", string trusted = null, string oldKey = null)
        {
            var app = Path.Combine(_dir, "app"); Directory.CreateDirectory(app);
            File.WriteAllText(Path.Combine(app, "OpTicXoptimizer.exe"), version); File.WriteAllText(Path.Combine(app, "OpTicX.Cli.exe"), "x");
            File.WriteAllText(Path.Combine(app, "OpTicX.Engine.dll"), trusted ?? New.PublicXml);
            Assert.Equal(0, Release.Prepare(app, Rel, version, "es", "en"));
            return Release.Sign(Rel, KeyFile("new.xml", New.PrivateXml), KeyFile("old.xml", oldKey ?? Old.PrivateXml), new[] { Old.PublicXml });
        }

        // What an installed app does with the published files: which signature file it reads and which key it trusts.
        string Update(string sigName, string trusted, string version = "0.9.10")
        {
            var src = new FakeUpdateSource();
            foreach (var f in Directory.GetFiles(Rel)) src.Files[Path.GetFileName(f)] = File.ReadAllBytes(f);
            var u = new AvailableUpdate { Version = new Version(version), ZipName = UpdateChecker.ZipNameFor(new Version(version)), ZipUrl = UpdateChecker.ZipNameFor(new Version(version)), ManifestUrl = UpdateChecker.ManifestName, SigUrl = sigName };
            return File.ReadAllText(Path.Combine(new UpdateInstaller(src, Path.Combine(_dir, "updates"), new[] { trusted }).Stage(u), "OpTicXoptimizer.exe"));
        }

        [Theory, InlineData("0.9.10"), InlineData("0.9.11"), InlineData("1.4.0")] // whichever versions were skipped
        public void OldAndNewApps_BothUpdate(string version)
        {
            Assert.Equal(0, Make(version));
            Assert.Equal(version, Update("update.json.sig", Old.PublicXml, version));
            Assert.Equal(version, Update(UpdateChecker.SigName, New.PublicXml, version));
        }

        [Fact] public void NewApp_RejectsTheOldKey()
        {
            Assert.Equal(0, Make());
            File.Copy(Path.Combine(Rel, UpdateChecker.LegacySigName), Path.Combine(Rel, UpdateChecker.SigName), true); // a leaked first key
            Assert.Equal("signature", Assert.Throws<UpdateRejectedException>(() => Update(UpdateChecker.SigName, New.PublicXml)).Reason);
        }

        void NothingSigned() => Assert.Empty(Directory.GetFiles(Rel, "*.sig*"));
        [Fact] public void AppThatStillTrustsTheOldKey_IsNotSigned() { Assert.Equal(4, Make(trusted: New.PublicXml + Old.PublicXml)); NothingSigned(); }
        [Fact] public void AppWithoutTheNewKey_IsNotSigned() { Assert.Equal(4, Make(trusted: Other.PublicXml)); NothingSigned(); }
        [Fact] public void WrongOldKey_IsNotSigned() { Assert.Equal(4, Make(oldKey: Other.PrivateXml)); NothingSigned(); }
        [Fact] public void ChangedZip_IsNotSigned()
        {
            Assert.Equal(0, Make());
            foreach (var f in Directory.GetFiles(Rel, "*.sig*")) File.Delete(f);
            File.AppendAllText(Path.Combine(Rel, "OpTicX-0.9.10.zip"), "x");
            Assert.Equal(5, Release.Sign(Rel, Path.Combine(_dir, "new.xml"), Path.Combine(_dir, "old.xml"), new[] { Old.PublicXml })); NothingSigned();
        }

        [Fact] public void MakeKey_LeavesTheOldPairAlone_AndNeverOverwrites()
        {
            var keys = Path.Combine(_dir, "keys"); Directory.CreateDirectory(keys);
            var embedded = Path.Combine(_dir, "src", "OpTicX.Engine", "Update"); Directory.CreateDirectory(embedded);
            File.WriteAllText(Path.Combine(keys, Release.LegacyPrivateName), "old");
            Assert.Equal(0, Release.MakeKey(_dir, keys));
            Assert.Equal("old", File.ReadAllText(Path.Combine(keys, Release.LegacyPrivateName)));
            var pub = File.ReadAllText(Path.Combine(embedded, "UpdatePublicKey.xml"));
            Assert.Equal(2, UpdateSignature.ParseKeys(pub).Count);
            Assert.DoesNotContain("<D>", pub);
            var made = File.ReadAllText(Path.Combine(keys, Release.PrivateName));
            Assert.Equal(2, Release.MakeKey(_dir, keys));
            Assert.Equal(made, File.ReadAllText(Path.Combine(keys, Release.PrivateName)));
        }

        [Fact] public void InstalledKeys_AreTheTwoOf099_AndPublicOnly()
        {
            Assert.Equal(2, Release.InstalledKeys().Count);
            Assert.All(Release.InstalledKeys(), k => Assert.DoesNotContain("<D>", k));
        }

        [Fact] public void SettingsThatComeUnticked_AreNotAddedByAnUpdate()
        {
            TweakDefinition T(string id, bool optIn) => new TweakDefinition { Id = id, Type = "toggle", Profiles = new List<string> { "competitivo" }, OptIn = optIn };
            var file = Path.Combine(_dir, "seen.txt");
            ProfileSeen.Save(file, new Catalog.Catalog { Tweaks = new List<TweakDefinition> { T("a", false) } });
            var now = new Catalog.Catalog { Tweaks = new List<TweakDefinition> { T("a", false), T("b", false), T("blurry", true) } };
            Assert.Equal(new[] { "b" }, ProfileSeen.Added(file, now, "competitivo"));
            Assert.True(ProfileSeen.Changed(file, now, "competitivo")); // the review still shows it
        }
    }
}
