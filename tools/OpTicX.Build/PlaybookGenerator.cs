using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using OpTicX.Engine.Catalog;

namespace OpTicX.Build
{
    public class GeneratedPlaybook { public string Conf { get; set; } public string MainYml { get; set; } }

    // Builds playbook.conf and Configuration/main.yml for one language from the catalog (spec 5.5).
    public static class PlaybookGenerator
    {
        // AME Wizard 0.8.4 refuses a RadioPage with more than 4 options, and a CheckboxPage with a TopLine and
        // a BottomLine with more than 2: each line takes one option's room (see PageCapacity).
        public const int MaxOptionsPerPage = 4;

        public static int PageCapacity(PageText pt) => MaxOptionsPerPage - (pt.TopLine == null ? 0 : 1) - (pt.BottomLine == null ? 0 : 1);
        // The last profiles share the profile page's 4th option and get their own radio page.
        const string MoreOption = "profile-max";
        const string Exe = "OpTicX.Cli.exe";
        static readonly string[] Ladder = CatalogValidator.KnownProfiles;
        // AME has no themes: a playbook's own look is its picture (playbook.png) and image buttons with a gradient.
        // Drawing (Images/<key>.png, 128 px high) and top and bottom colours of each button; AME refuses equal colours, #000000 and #FFFFFF.
        public static readonly IReadOnlyDictionary<string, (string Top, string Bottom)> ButtonColors = new Dictionary<string, (string, string)>
        {
            ["profile-seguro"] = ("#06799A", "#08C9F5"), ["profile-competitivo"] = ("#0F56C4", "#168BFF"), ["profile-extremo"] = ("#4B2FC0", "#8E72FF"),
            [MoreOption] = ("#A3371B", "#FF9A3D"), ["profile-torneo"] = ("#9A5B00", "#FFC13D"), ["profile-hardcore"] = ("#7A1030", "#FF3D5E"),
        };
        static readonly string[] Prefixes = { "seg", "comp", "ext", "tor", "hc" }; // index-aligned with Ladder
        static readonly string[] WarningPages = { "extremo", "torneo", "hardcore" };
        static readonly string[] PageKeys = { "review", "extremo", "torneo", "hardcore", "hardcore-confirm", "profile-max", "wallpaper" };
        static readonly string[] Builds = { "19045", "22631", "26100", "26200", "26300" };

        // review accepts any profile; warning pages rank as the profile of the same name.
        static int Rank(string pageOrProfile) => pageOrProfile == "review" ? 0 : Array.IndexOf(Ladder, pageOrProfile);

        // App-only groups (no tweak in any profile, e.g. Wi-Fi) have no playbook text and never reach AME.
        static List<IGrouping<string, TweakDefinition>> ToggleGroups(Catalog catalog) =>
            catalog.Tweaks.Where(t => t.Type == "toggle").GroupBy(t => t.Group).Where(g => g.Any(t => t.Profiles?.Count > 0))
                .OrderBy(g => g.Key, StringComparer.Ordinal).ToList();

        static bool HasProfile(IEnumerable<TweakDefinition> group, string profile) => group.Any(t => t.Profiles?.Contains(profile) == true);

        public static IReadOnlyList<string> Validate(Catalog catalog, PlaybookText text)
        {
            var errors = new List<string>();
            void Need(string what, LocalizedText t)
            {
                if (string.IsNullOrWhiteSpace(t?.Es) || string.IsNullOrWhiteSpace(t?.En)) errors.Add(what + ": empty ES/EN text");
            }

            var groupTexts = text.Groups ?? new Dictionary<string, GroupText>();
            var groups = ToggleGroups(catalog);
            foreach (var g in groups)
            {
                // Its Hardcore checkbox would be named hc-confirm and satisfy the Hardcore confirmation.
                if (g.Key == "confirm") errors.Add("group 'confirm' is reserved (hc-confirm is the Hardcore confirmation)");
                if (!groupTexts.TryGetValue(g.Key ?? "", out var gt) || gt == null) { errors.Add("group '" + g.Key + "' has no entry in groups"); continue; }
                if (g.Select(t => t.OptIn).Distinct().Count() > 1) errors.Add("group '" + g.Key + "' mixes opt-in and checked tweaks");
                if (Rank(gt.Page) < 0) { errors.Add("group '" + g.Key + "' has unknown page '" + gt.Page + "'"); continue; }
                foreach (var t in g.Where(t => (t.Profiles ?? new List<string>()).Any(p => Rank(p) < Rank(gt.Page))))
                    errors.Add("group '" + g.Key + "' on page '" + gt.Page + "' has '" + t.Id + "' from an earlier profile");
                if (gt.Page == "review")
                    foreach (var t in g.Where(t => t.Risk == "high"))
                        errors.Add("'" + t.Id + "' has risk high but its group '" + g.Key + "' is on the review page");
            }
            foreach (var unused in groupTexts.Keys.Except(groups.Select(g => g.Key)))
                errors.Add("groups entry '" + unused + "' is not used by any toggle");
            foreach (var kv in groupTexts) Need("groups." + kv.Key, kv.Value?.Text);

            foreach (var p in Ladder)
            {
                if (text.Profiles == null || !text.Profiles.TryGetValue(p, out var pt) || pt == null) { errors.Add("profile '" + p + "' has no text"); continue; }
                Need("profiles." + p, pt);
                Need("profiles." + p + ".name", pt.Name);
            }

            if (!Guid.TryParse(text.UniqueId, out _)) errors.Add("unique-id is not a GUID");
            if (string.IsNullOrWhiteSpace(text.Username)) errors.Add("username is empty");
            Need("title", text.Title);
            Need("short-description", text.ShortDescription);
            Need("description", text.Description);
            Need("details", text.Details);
            Need("progress-text", text.ProgressText);
            Need("profile-page.top-line", text.ProfilePage?.TopLine);
            Need("profile-page.description", text.ProfilePage?.Description);
            Need("profile-page.option", text.ProfilePage?.Option);
            foreach (var k in PageKeys)
            {
                if (text.Pages == null || !text.Pages.TryGetValue(k, out var page) || page == null) { errors.Add("pages." + k + " is missing"); continue; }
                Need("pages." + k + ".description", page.Description);
            }
            if (text.Pages != null && text.Pages.TryGetValue("hardcore-confirm", out var confirm) && confirm != null) Need("pages.hardcore-confirm.option", confirm.Option);
            if (text.Pages != null && text.Pages.TryGetValue(WallpaperPage, out var wpText) && wpText != null) Need("pages.wallpaper.option", wpText.Option);
            // Spec 5.5: the Torneo page carries the Tamper Protection instructions and its settings link.
            if (text.Pages != null && text.Pages.TryGetValue("torneo", out var torneo) && torneo != null)
            {
                Need("pages.torneo.top-line", torneo.TopLine);
                Need("pages.torneo.bottom-line", torneo.BottomLine);
                if (string.IsNullOrWhiteSpace(torneo.Link)) errors.Add("pages.torneo.link is empty");
            }
            Need("status.install", text.Status?.Install);
            Need("status.apply", text.Status?.Apply);
            return errors;
        }

        // Call Validate first: missing texts here throw.
        public const string WallpaperPage = "wallpaper", WallpaperOption = "opticx-wallpaper";

        public static GeneratedPlaybook Generate(Catalog catalog, PlaybookText text, string lang, string version)
        {
            string G(LocalizedText t) => PlaybookText.Get(t, lang);
            XElement Box(string name, string label, bool isChecked) =>
                new XElement("CheckboxOption", new XAttribute("IsChecked", isChecked ? "true" : "false"), new XElement("Text", label), new XElement("Name", name));
            XElement Page(PageText pt, string profile, IEnumerable<XElement> boxes, LocalizedText top = null) =>
                new XElement("CheckboxPage", new XAttribute("DependsOn", "profile-" + profile), new XAttribute("Description", G(pt.Description)),
                    (top ?? pt.TopLine) == null ? null : new XElement("TopLine", new XAttribute("Text", G(top ?? pt.TopLine))),
                    new XElement("Options", boxes),
                    pt.BottomLine == null ? null : new XElement("BottomLine", new XAttribute("Text", G(pt.BottomLine)), pt.Link == null ? null : new XAttribute("Link", pt.Link)));

            var groups = ToggleGroups(catalog);
            XElement Button(string name, LocalizedText label) => new XElement("RadioImageOption", new XElement("Text", G(label)), new XElement("Name", name),
                new XElement("FileName", name), new XElement("GradientTopColor", ButtonColors[name].Top), new XElement("GradientBottomColor", ButtonColors[name].Bottom));
            var first = Ladder.Take(MaxOptionsPerPage - 1).ToArray();
            var rest = Ladder.Skip(first.Length).ToArray();
            var pages = new XElement("FeaturePages",
                new XElement("RadioImagePage", new XAttribute("DefaultOption", "profile-" + first[0]), new XAttribute("IsRequired", "true"), new XAttribute("Description", G(text.ProfilePage.Description)),
                    text.ProfilePage.TopLine == null ? null : new XElement("TopLine", new XAttribute("Text", G(text.ProfilePage.TopLine))),
                    new XElement("Options", first.Select(p => Button("profile-" + p, text.Profiles[p].Name)), Button(MoreOption, text.ProfilePage.Option))),
                new XElement("RadioImagePage", new XAttribute("DependsOn", MoreOption), new XAttribute("DefaultOption", "profile-" + rest[0]), new XAttribute("IsRequired", "true"),
                    new XAttribute("Description", G(text.Pages[MoreOption].Description)),
                    new XElement("Options", rest.Select(p => Button("profile-" + p, text.Profiles[p].Name)))));
            for (var i = 0; i < Ladder.Length; i++)
            {
                var p = Ladder[i];
                foreach (var kind in new[] { "review" }.Concat(WarningPages.Where(k => Rank(k) <= i)))
                {
                    var inPage = groups.Where(g => text.Groups[g.Key].Page == kind && HasProfile(g, p)).ToList();
                    var size = PageCapacity(text.Pages[kind]);
                    for (int s = 0, take; s < inPage.Count; s += take)
                    {
                        // The buttons only carry the profile's name: its first page explains it, in one option's room.
                        var intro = kind == "review" && s == 0 && text.Pages[kind].TopLine == null ? text.Profiles[p] : null;
                        take = size - (intro == null ? 0 : 1);
                        pages.Add(Page(text.Pages[kind], p, inPage.Skip(s).Take(take)
                            .Select(g => Box(Prefixes[i] + "-" + g.Key, G(text.Groups[g.Key].Text), !g.First().OptIn)), intro));
                    }
                }
                if (p == "hardcore")
                {
                    var confirm = text.Pages["hardcore-confirm"];
                    pages.Add(Page(confirm, p, new[] { Box("hc-confirm", G(confirm.Option), false) }));
                }
            }
            // Independent of the profile: the wallpaper box (checked), applied by --finish only.
            // Validate requires the page; a text without it (older test fixtures) simply has no wallpaper option.
            var hasWallpaper = text.Pages.TryGetValue(WallpaperPage, out var wp) && wp != null;
            // Right after the profile pages, so the Hardcore confirmation stays the last page before installing.
            if (hasWallpaper) pages.Elements("RadioImagePage").Last().AddAfterSelf(new XElement("CheckboxPage", new XAttribute("Description", G(wp.Description)),
                wp.TopLine == null ? null : new XElement("TopLine", new XAttribute("Text", G(wp.TopLine))),
                new XElement("Options", Box(WallpaperOption, G(wp.Option), true))));

            var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Playbook",
                new XElement("Name", "OpTicX"), // AME Wizard 0.8.4 refuses "OpTicXoptimizer" as too long; the Title is what users see
                new XElement("Username", text.Username),
                new XElement("Title", G(text.Title)),
                new XElement("ShortDescription", G(text.ShortDescription)),
                new XElement("Description", G(text.Description)),
                new XElement("Details", G(text.Details)),
                new XElement("Version", version),
                new XElement("UniqueId", text.UniqueId),
                new XElement("SupportedBuilds", Builds.Select(b => new XElement("string", b))),
                new XElement("Requirements", new XElement("Requirement", "NoPendingUpdates"), new XElement("Requirement", "PluggedIn")),
                new XElement("ProgressText", G(text.ProgressText)),
                pages));

            // Single-quoted YAML scalars: only the quote itself needs escaping (doubled).
            string Q(string s) => "'" + s.Replace("'", "''") + "'";
            string Opt(string option) => option == null ? "" : ", option: " + Q(option);
            string Run(string args, string option = null, string exitCodes = null) =>
                "!run: {exe: " + Q(Exe) + ", args: " + Q(args) + ", runas: currentUserElevated, exeDir: true" + Opt(option)
                + (exitCodes == null ? "" : ", handleExitCodes: " + exitCodes) + "}";
            string Status(string status, string option = null) => "!writeStatus: {status: " + Q(status) + Opt(option) + "}";
            // Hardcore only runs after the extra confirmation.
            string Gate(string p) => p == "hardcore" ? "hc-confirm" : "profile-" + p;

            var actions = new List<string> { Status(G(text.Status.Install)), Run("--install", exitCodes: "{'!0': halt}"), Run("--begin"), Run("--boot-guard", exitCodes: "{'!0': log}") };
            // The last prepare wins. Hardcore first: hc-confirm can stay ticked after the user goes back and picks
            // another profile. Then the second radio page, whose choice can also stay after the user goes back
            // and picks a first-page profile; the first page's prepares run last and overwrite the session.
            actions.AddRange(Ladder.OrderBy(p => p == "hardcore" ? 0 : rest.Contains(p) ? 1 : 2).Select(p => Run("--prepare --profile " + p, Gate(p))));
            for (var i = 0; i < Ladder.Length; i++)
            {
                var p = Ladder[i];
                var inProfile = groups.Where(g => HasProfile(g, p)).ToList();
                if (inProfile.Count == 0) continue;
                actions.Add(Status(G(text.Status.Apply).Replace("{0}", G(text.Profiles[p].Name)), Gate(p)));
                actions.AddRange(inProfile.Select(g => Run("--apply-group " + g.Key + " --profile " + p, Prefixes[i] + "-" + g.Key, "{'1': log}")));
            }
            if (hasWallpaper) actions.Add(Run("--want-wallpaper", WallpaperOption, "{'!0': log}"));
            actions.Add(Run("--finish --lang " + lang, exitCodes: "{'!0': log}"));

            var yml = new StringBuilder("title: " + Q(G(text.Title)) + "\nactions:\n");
            foreach (var a in actions) yml.Append("  - ").Append(a).Append('\n');
            return new GeneratedPlaybook { Conf = doc.Declaration + "\r\n" + doc, MainYml = yml.ToString() };
        }
    }
}
