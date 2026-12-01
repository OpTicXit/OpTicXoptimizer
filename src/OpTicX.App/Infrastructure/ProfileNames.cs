using System.Collections.Generic;
using System.Linq;

namespace OpTicX.App.Infrastructure
{
    // Single WPF-free source of profile display names; a test keeps Ids equal to CatalogValidator.KnownProfiles.
    public static class ProfileNames
    {
        static readonly KeyValuePair<string, string[]>[] Names =
        {
            new KeyValuePair<string, string[]>("seguro", new[] { "Seguro", "Safe" }),
            new KeyValuePair<string, string[]>("competitivo", new[] { "Competitivo", "Competitive" }),
            new KeyValuePair<string, string[]>("extremo", new[] { "Extremo", "Extreme" }),
            new KeyValuePair<string, string[]>("torneo", new[] { "Torneo", "Tournament" }),
            new KeyValuePair<string, string[]>("hardcore", new[] { "Hardcore", "Hardcore" }),
        };

        public static IEnumerable<string> Ids => Names.Select(n => n.Key);

        // language: "es" | "en". Unknown ids are shown as-is.
        public static string Label(string profileId, string language)
        {
            var n = Names.FirstOrDefault(x => x.Key == profileId).Value;
            return n == null ? profileId : n[language == "es" ? 0 : 1];
        }
    }
}
