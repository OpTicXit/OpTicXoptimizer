using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Build;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.Install;
using OpTicX.Engine.Overclock;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class CatalogReviewTests
    {
        static LocalizedText L(string s) => new LocalizedText { Es = s, En = s };

        static TweakDefinition T(string id, string group, string firstProfile) => new TweakDefinition
        {
            Id = id, Group = group, Type = "toggle", Risk = "low", Name = L(id + " nombre"), Does = L(id + " hace"), Tradeoff = L(id + " pierde"),
            Profiles = firstProfile == null ? new List<string>() : CatalogValidator.KnownProfiles.SkipWhile(p => p != firstProfile).ToList(),
            Sources = new List<string> { "https://example.com/" + id },
        };

        static PlaybookText Text() => new PlaybookText
        {
            Profiles = CatalogValidator.KnownProfiles.ToDictionary(p => p, p => new ProfileText { Name = L(char.ToUpperInvariant(p[0]) + p.Substring(1)) }),
        };

        // "## " sections keyed by their heading line.
        static Dictionary<string, string> Sections(string doc) =>
            doc.Replace("\r\n", "\n").Split(new[] { "\n## " }, StringSplitOptions.None).Skip(1)
                .ToDictionary(s => s.Split('\n')[0], s => s);

        static int Count(string s, string what) => (s.Length - s.Replace(what, "").Length) / what.Length;

        [Fact]
        public void CatalogReview_ListsEveryTweakOnce()
        {
            var cat = new Catalog.Catalog { Tweaks = { T("tweak-a", "g1", "seguro"), T("tweak-b", "g2", "torneo"), T("tweak-c", "g3", null) } };
            var sections = Sections(CatalogReview.Render(cat, Text()));
            var home = new Dictionary<string, string> { ["`tweak-a`"] = "Seguro", ["`tweak-b`"] = "Torneo", ["`tweak-c`"] = "Solo en la app" };
            foreach (var kv in home)
            {
                Assert.True(sections.ContainsKey(kv.Value), "no section " + kv.Value);
                foreach (var s in sections.Where(s => s.Key != "Fuentes"))
                    Assert.True(Count(s.Value, kv.Key) == (s.Key == kv.Value ? 1 : 0), kv.Key + " appears " + Count(s.Value, kv.Key) + " times in " + s.Key);
                Assert.Contains(kv.Key, sections["Fuentes"]);
            }
            Assert.Contains("https://example.com/tweak-b", sections["Fuentes"]);
            // Ladder order.
            var order = CatalogValidator.KnownProfiles.Select(p => sections.Keys.ToList().IndexOf(char.ToUpperInvariant(p[0]) + p.Substring(1))).ToList();
            Assert.Equal(order.OrderBy(i => i), order);
            Assert.DoesNotContain(-1, order);
        }

        [Fact]
        public void CatalogReview_EscapesPipes()
        {
            var t = T("tweak-a", "g1", "seguro");
            t.Does = L("a | b\r\nc\nd");
            var doc = CatalogReview.Render(new Catalog.Catalog { Tweaks = { t } }, Text());
            var row = doc.Split('\n').Single(l => l.StartsWith("|") && l.Contains("`tweak-a`"));
            Assert.Contains(@"a \| b c d", row);
            // 7 columns -> 8 unescaped separators.
            Assert.Equal(8, row.Where((ch, i) => ch == '|' && (i == 0 || row[i - 1] != '\\')).Count());
        }

        static DriverNote N(string name)
        {
            DriverNoteSide S() => new DriverNoteSide { Pros = L(name + " ventaja"), Cons = L(name + " riesgo") };
            return new DriverNote { Name = L(name), Summary = L(name + " resumen"), Gaming = S(), Laptop = S(), OldPc = S() };
        }

        [Fact]
        public void RenderDriverNotes_lists_every_class_and_vendor()
        {
            var data = new DriverNotesData
            {
                Classes = new Dictionary<string, DriverNote> { ["{4d36e968-e325-11ce-bfc1-08002be10318}"] = N("Tarjeta gráfica"), ["wifi"] = N("Wi-Fi") },
                Vendors = new Dictionary<string, DriverVendor> { ["amd"] = new DriverVendor { Aliases = new List<string> { "AMD", "ATI Technologies" }, Note = N("AMD") } },
                VendorClasses = new Dictionary<string, DriverNote> { ["amd|{4d36e968-e325-11ce-bfc1-08002be10318}"] = N("AMD gráfica") },
                Generic = N("Otro dispositivo"),
            };
            var doc = CatalogReview.RenderDriverNotes(data);
            Assert.StartsWith("## Notas de drivers", doc.TrimStart('\n'));
            foreach (var name in new[] { "Tarjeta gráfica", "Wi-Fi", "AMD", "AMD gráfica", "Otro dispositivo" }) Assert.Contains(name, doc);
            foreach (var text in new[] { "Wi-Fi resumen", "AMD gráfica ventaja", "Otro dispositivo riesgo", "Alias: AMD, ATI Technologies", "`amd|{4d36e968-e325-11ce-bfc1-08002be10318}`" }) Assert.Contains(text, doc);
            // A missing note side renders as a dash, it does not throw.
            data.Generic = new DriverNote { Name = L("Vacía") };
            Assert.Contains("Vacía", CatalogReview.RenderDriverNotes(data));
        }

        [Fact]
        public void RenderInstallNotes_ListsEveryKeyInSpanish()
        {
            var t = new InstallNotesText
            {
                FileName = L("Notas.txt"), Title = L("Título notas"), ProfileLabel = L("Perfil"), DateLabel = L("Fecha"), WindowsLabel = L("Windows"),
                UnknownProfile = L("perfil desconocido"), Applied = L("Aplicados"), AppsRemoved = L("Apps quitadas"), OtherActive = L("Otros activos"),
                Skipped = L("Omitidos"), Boot = L("Arranque"), Undo = L("Deshacer"), Reboot = L("Reinicio"), NotCompatible = L("no compatible"),
                Tamper = L("alteraciones"), NotApplied = L("no aplicado"), Partial = L("parcial"), Error = L("error"), MenuOk = L("menú ok"),
                MenuFixed = L("menú arreglado"), MenuFailed = L("menú falló"), RecoveryOk = L("recuperación ok"), RecoveryFailed = L("recuperación falló"),
                UndoText = L("texto deshacer"), BeforeOpticxText = L("texto antes"), RebootText = L("texto reinicio"),
                Profiles = new Dictionary<string, LocalizedText> { ["seguro"] = L("Seguro") },
                Categories = new Dictionary<string, LocalizedText> { ["gaming"] = L("Juegos") },
            };
            var doc = CatalogReview.RenderInstallNotes(t);
            Assert.StartsWith("## Notas de la instalación", doc.TrimStart('\n'));
            foreach (var s in new[] { "Notas.txt", "Título notas", "perfil desconocido", "Aplicados", "Omitidos", "Arranque", "no compatible", "menú arreglado",
                                      "recuperación falló", "texto deshacer", "texto antes", "texto reinicio", "Seguro", "Juegos" }) Assert.Contains(s, doc);
        }

        [Fact]
        public void RenderOverclock_lists_guides_and_patterns()
        {
            var c = new OverclockContent
            {
                UnlockedCpuPatterns = new List<string> { @"\A.*\bi[3579]-[0-9]{4,5}K\b.*\z" },
                RamPartPatterns = new List<RamPartPattern>
                {
                    new RamPartPattern { Brand = "Corsair", Regex = @"\ACM(?<mts>[0-9]{4})\z", Multiplier = 0 },
                    new RamPartPattern { Brand = "Kingston", Regex = @"\AKF4(?<mts>32|36)\z", Multiplier = 100 },
                },
                Guides = new Dictionary<string, LocalizedText> { ["ram-xmp-asus"] = L("1. Entra en la BIOS.\n2. Elige XMP."), ["cpu-locked"] = L("Bloqueado.") },
            };
            var doc = CatalogReview.RenderOverclock(c);
            Assert.StartsWith("## Overclock: patrones y guías", doc.TrimStart('\n'));
            foreach (var text in new[] { "`" + @"\A.*\bi[3579]-[0-9]{4,5}K\b.*\z" + "`", "Corsair", "`" + @"\ACM(?<mts>[0-9]{4})\z" + "`", "× 100", "`ram-xmp-asus`", "1. Entra en la BIOS.\n2. Elige XMP.", "`cpu-locked`", "Bloqueado." })
                Assert.Contains(text, doc);
            // Multiplier 0 counts as 1, as in RamAnalysis.
            Assert.Contains("× 1)", doc);
            // Empty content still renders the heading.
            Assert.StartsWith("## Overclock: patrones y guías", CatalogReview.RenderOverclock(OverclockContent.Empty).TrimStart('\n'));
        }
    }
}
