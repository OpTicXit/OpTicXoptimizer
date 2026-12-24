using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Build
{
    // Long text (top of the profile's first page) plus the bare name (its button and the status texts).
    public class ProfileText : LocalizedText { public LocalizedText Name { get; set; } }

    public class PageText
    {
        public LocalizedText Description { get; set; }
        public LocalizedText TopLine { get; set; }
        public LocalizedText BottomLine { get; set; }
        public string Link { get; set; }
        public LocalizedText Option { get; set; }
    }

    // Page: review|extremo|torneo|hardcore.
    public class GroupText { public string Page { get; set; } public LocalizedText Text { get; set; } }

    // Apply may contain {0} for the profile name.
    public class StatusText { public LocalizedText Install { get; set; } public LocalizedText Apply { get; set; } }

    // catalog-notes/playbook.yml: every visible playbook text, ES/EN.
    public class PlaybookText
    {
        public string UniqueId { get; set; }
        public string Username { get; set; }
        public LocalizedText Title { get; set; }
        public LocalizedText ShortDescription { get; set; }
        public LocalizedText Description { get; set; }
        public LocalizedText Details { get; set; }
        public LocalizedText ProgressText { get; set; }
        public PageText ProfilePage { get; set; }
        public Dictionary<string, ProfileText> Profiles { get; set; } = new Dictionary<string, ProfileText>();
        public Dictionary<string, PageText> Pages { get; set; } = new Dictionary<string, PageText>();
        public Dictionary<string, GroupText> Groups { get; set; } = new Dictionary<string, GroupText>();
        public StatusText Status { get; set; }

        public static PlaybookText Load(string path) =>
            new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                .Deserialize<PlaybookText>(File.ReadAllText(path));

        // lang: "es" | anything else = English.
        public static string Get(LocalizedText t, string lang) => lang == "es" ? t?.Es : t?.En;
    }
}
