using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Install;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class InstallNotesTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-in-" + Guid.NewGuid().ToString("N"));
        public InstallNotesTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static LocalizedText L(string es, string en) => new LocalizedText { Es = es, En = en };

        static readonly InstallNotesText Text = new InstallNotesText
        {
            FileName = L("Notas.txt", "Notes.txt"), Title = L("TITULO", "TITLE"), ProfileLabel = L("Perfil", "Profile"),
            DateLabel = L("Fecha", "Date"), WindowsLabel = L("Windows", "Windows"), UnknownProfile = L("PERFIL?", "PROFILE?"),
            Applied = L("APLICADO", "APPLIED"), AppsRemoved = L("APPS", "APPS-EN"), OtherActive = L("OTROS", "OTHER"),
            Skipped = L("OMITIDO", "SKIPPED"), Boot = L("ARRANQUE", "BOOT"), Undo = L("DESHACER", "UNDO"), Reboot = L("REINICIO", "REBOOT"),
            NotCompatible = L("no-compat", "not-compat"), Tamper = L("tamper-es", "tamper-en"), NotApplied = L("no-aplicado", "not-applied"),
            Partial = L("parcial", "partial"), Error = L("fallo", "failed"),
            MenuOk = L("menu-ok", "menu-ok-en"), MenuFixed = L("menu-arreglado", "menu-fixed"), MenuFailed = L("menu-fallo", "menu-failed"),
            RecoveryOk = L("rec-ok", "rec-ok-en"), RecoveryFailed = L("rec-fallo", "rec-failed"),
            UndoText = L("undo-es", "undo-en"), BeforeOpticxText = L("antes-es", "before-en"), RebootText = L("reboot-es", "reboot-en"),
            Profiles = new Dictionary<string, LocalizedText> { ["competitivo"] = L("Competitivo", "Competitive") },
            Categories = new Dictionary<string, LocalizedText> { ["gaming"] = L("Juegos", "Gaming"), ["network"] = L("Red", "Network") },
        };

        class BoomChange : IChange
        {
            public string Key => "boom"; public Scope Scope => Scope.Machine; public string AppliedValue => "0"; public string DefaultValue => "1";
            public bool TargetExists() => true;
            public string ReadCurrent() => throw new InvalidOperationException("boom");
            public void Write(string value) { }
        }

        static TweakDefinition Tweak(string id, string cat, string[] profiles, bool appx = false, string[] cond = null) => new TweakDefinition
        {
            Id = id, Category = cat, Type = "toggle", Profiles = profiles.ToList(), Conditions = cond?.ToList(),
            Name = L("N-" + id, "NE-" + id), Does = L("hace-" + id, "does-" + id), Tradeoff = L("coste-" + id, "cost-" + id),
            Changes = new List<ChangeSpec> { appx ? new ChangeSpec { Appx = new AppxSpec { Package = "p" } } : new ChangeSpec { Registry = new RegistrySpec() } },
        };

        // value "0" = applied, "5" = not applied (FakeChange applied = "0").
        string Render(Catalog.Catalog cat, Dictionary<string, IChange> changes, string profile, string lang = "es", BootGuardResult boot = null,
                      Func<TweakDefinition, bool> compat = null, bool tamperOn = false)
        {
            var backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json"));
            var engine = new TweakEngine(backup, t => new[] { changes[t.Id] }, compat ?? (t => true), s => { }, () => false);
            var sys = new SystemInfo(19045, false, new List<string>(), tamperOn);
            return InstallNotes.Render(cat, engine, sys, profile, lang, boot, new DateTime(2026, 12, 2, 9, 5, 0), Text);
        }

        static FakeChange On() => new FakeChange("a", "0", "0", "1");
        static FakeChange Off() => new FakeChange("a", "5", "0", "1");

        [Fact] public void Applied_ListsNameDoesTradeoff_GroupedByCategory()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("g", "gaming", new[] { "competitivo" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["g"] = On() }, "competitivo");
            Assert.Contains("APLICADO", s);
            Assert.Contains("Juegos", s);
            Assert.Contains("N-g", s); Assert.Contains("hace-g", s); Assert.Contains("coste-g", s);
            Assert.Contains("Competitivo", s);
            Assert.Contains("2026-12-02 09:05", s);
            Assert.Contains("\r\n", s);
        }

        [Fact] public void AppxFunctions_GoToAppsRemoved_NotCategoryList()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("app", "apps", new[] { "competitivo" }, appx: true) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["app"] = On() }, "competitivo");
            Assert.Contains("APPS", s);
            Assert.DoesNotContain("APLICADO", s);
            Assert.DoesNotContain("hace-app", s);
            Assert.Contains("N-app", s);
        }

        [Fact] public void AppxOutsideProfile_NotInAppsRemoved()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("app", "apps", new[] { "otro" }, appx: true) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["app"] = On() }, "competitivo");
            Assert.DoesNotContain("N-app", s);
        }

        [Fact] public void AppxPartial_InProfile_ListedInAppsRemovedWithPartialLabel()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("app", "apps", new[] { "competitivo" }, appx: true) } };
            var backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json"));
            var engine = new TweakEngine(backup, t => new IChange[] { On(), Off() }, t => true, s => { }, () => false);
            var s2 = InstallNotes.Render(cat, engine, new SystemInfo(19045, false, new List<string>()), "competitivo", "es", null, DateTime.Now, Text);
            Assert.Contains("APPS", s2);
            Assert.Contains("N-app (parcial)", s2);
        }

        [Fact] public void Write_OtherLanguageFileLocked_StillWritesNotes()
        {
            var en = Path.Combine(_dir, "Notes.txt");
            File.WriteAllText(en, "old");
            using (new FileStream(en, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var path = InstallNotes.Write(_dir, "es", "hola", Text);
                Assert.True(File.Exists(path));
            }
        }

        [Fact] public void NotCompatible_WithTamperCondition_ShowsTamperReason()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("d", "security", new[] { "competitivo" }, cond: new[] { "tamper-off" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["d"] = On() }, "competitivo", compat: t => false, tamperOn: true);
            Assert.Contains("OMITIDO", s);
            Assert.Contains("tamper-es", s);
            Assert.DoesNotContain("no-compat", s);
        }

        [Fact] public void NotCompatible_WithoutTamper_ShowsNotCompatible_AndNotApplied()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("c", "gaming", new[] { "competitivo" }), Tweak("n", "gaming", new[] { "competitivo" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["c"] = On(), ["n"] = Off() }, "competitivo", compat: t => t.Id != "c");
            Assert.Contains("N-c: no-compat", s);
            Assert.Contains("N-n: no-aplicado", s);
        }

        [Fact] public void DetectThrows_ListedUnderSkippedWithError_RestRenders()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("bad", "gaming", new[] { "competitivo" }), Tweak("ok", "gaming", new[] { "competitivo" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["bad"] = new BoomChange(), ["ok"] = On() }, "competitivo");
            Assert.Contains("N-bad: fallo (boom)", s);
            Assert.Contains("hace-ok", s);
        }

        [Fact] public void NullProfile_SaysUnknownProfile_AndListsAppliedToggles()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("g", "gaming", new[] { "competitivo" }) } };
            foreach (var p in new string[] { null, "" })
            {
                var s = Render(cat, new Dictionary<string, IChange> { ["g"] = On() }, p);
                Assert.Contains("PERFIL?", s);
                Assert.Contains("OTROS", s);
                Assert.Contains("N-g", s);
                Assert.DoesNotContain("APLICADO", s);
                Assert.DoesNotContain("OMITIDO", s);
            }
        }

        [Fact] public void AppliedOutsideProfile_ListedUnderOtherActive()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("x", "network", new[] { "extremo" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["x"] = On() }, "competitivo");
            Assert.Contains("OTROS", s);
            Assert.Contains("N-x", s);
            Assert.DoesNotContain("hace-x", s);
        }

        [Fact] public void Partial_CountsAsAppliedWithReason()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("p", "gaming", new[] { "competitivo" }) } };
            var backup = new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json"));
            var engine = new TweakEngine(backup, t => new IChange[] { On(), Off() }, t => true, s => { }, () => false);
            var s2 = InstallNotes.Render(cat, engine, new SystemInfo(19045, false, new List<string>()), "competitivo", "es", null, DateTime.Now, Text);
            Assert.Contains("N-p (parcial)", s2);
        }

        [Fact] public void BootNull_OmitsBootSection()
        {
            var cat = new Catalog.Catalog();
            Assert.DoesNotContain("ARRANQUE", Render(cat, new Dictionary<string, IChange>(), "competitivo"));
        }

        [Fact] public void BootFixed_ShowsMenuFixed()
        {
            var s = Render(new Catalog.Catalog(), new Dictionary<string, IChange>(), "competitivo",
                boot: new BootGuardResult { Menu = BootOutcome.Fixed, Recovery = BootOutcome.Ok });
            Assert.Contains("ARRANQUE", s);
            Assert.Contains("menu-arreglado", s);
            Assert.Contains("rec-ok", s);
        }

        [Fact] public void Render_English_UsesEnglishCopy()
        {
            var cat = new Catalog.Catalog { Tweaks = { Tweak("g", "gaming", new[] { "competitivo" }) } };
            var s = Render(cat, new Dictionary<string, IChange> { ["g"] = On() }, "competitivo", "en");
            Assert.Contains("TITLE", s); Assert.Contains("APPLIED", s); Assert.Contains("Gaming", s);
            Assert.Contains("does-g", s); Assert.Contains("Competitive", s); Assert.Contains("reboot-en", s);
            Assert.DoesNotContain("TITULO", s);
        }

        [Fact] public void Write_UsesBomAndLanguageFileName_DeletesOtherLanguageFile()
        {
            var en = Path.Combine(_dir, "Notes.txt");
            File.WriteAllText(en, "old");
            var path = InstallNotes.Write(_dir, "es", "hola", Text);
            Assert.Equal(Path.Combine(_dir, "Notas.txt"), path);
            Assert.False(File.Exists(en));
            var b = File.ReadAllBytes(path);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, b.Take(3).ToArray());
        }
    }
}
