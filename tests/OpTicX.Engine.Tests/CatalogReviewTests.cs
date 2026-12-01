using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Build;
using OpTicX.Engine.Catalog;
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
    }
}
