using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using OpTicX.Build;
using OpTicX.Engine.Catalog;
using Xunit;
using YamlDotNet.RepresentationModel;

namespace OpTicX.Engine.Tests
{
    public class PlaybookGeneratorTests
    {
        static LocalizedText L(string s) => new LocalizedText { Es = s + " es", En = s + " en" };

        static TweakDefinition T(string id, string group, string firstProfile, string risk = "low", bool optIn = false) => new TweakDefinition
        {
            Id = id, Group = group, Type = "toggle", Risk = risk, OptIn = optIn,
            Profiles = CatalogValidator.KnownProfiles.SkipWhile(p => p != firstProfile).ToList(),
        };

        static Catalog.Catalog Cat(params TweakDefinition[] t) => new Catalog.Catalog { Tweaks = t.ToList() };

        static PlaybookText Text(params (string group, string page)[] groups) => new PlaybookText
        {
            UniqueId = "11111111-2222-4333-8444-555555555555", Username = "OpTicX",
            Title = L("title"), ShortDescription = L("short"), Description = L("desc"), Details = L("details"), ProgressText = L("progress"),
            ProfilePage = new PageText { Description = L("profile page"), TopLine = L("profile top"), Option = L("more") },
            Profiles = CatalogValidator.KnownProfiles.ToDictionary(p => p, p => new ProfileText { Es = p + " es", En = p + " en", Name = L(p) }),
            Pages = new Dictionary<string, PageText>
            {
                ["review"] = new PageText { Description = L("review") },
                ["profile-max"] = new PageText { Description = L("max") },
                ["extremo"] = new PageText { Description = L("extremo"), TopLine = L("ext top") },
                ["torneo"] = new PageText { Description = L("torneo"), TopLine = L("tor top"), BottomLine = L("tor bottom"), Link = "windowsdefender://threatsettings" },
                ["hardcore"] = new PageText { Description = L("hardcore"), TopLine = L("hc top") },
                ["hardcore-confirm"] = new PageText { Description = L("confirm"), TopLine = L("confirm top"), Option = L("confirm option") },
                ["wallpaper"] = new PageText { Description = L("wall"), TopLine = L("wall top"), Option = L("wall option") },
            },
            Groups = groups.ToDictionary(g => g.group, g => new GroupText { Page = g.page, Text = L(g.group) }),
            Status = new StatusText { Install = L("installing"), Apply = new LocalizedText { Es = "Aplicando {0}", En = "Applying {0}" } },
        };

        static IEnumerable<XElement> Options(XDocument d) => d.Descendants("CheckboxOption");
        static XElement Option(XDocument d, string name) => Options(d).SingleOrDefault(o => (string)o.Element("Name") == name);

        // `- !run: {…}` parses as a flow mapping tagged "!run:" (':' is a valid tag character).
        static List<(string tag, YamlMappingNode body)> Actions(string mainYml)
        {
            var ys = new YamlStream();
            ys.Load(new StringReader(mainYml));
            var root = (YamlMappingNode)ys.Documents[0].RootNode;
            return ((YamlSequenceNode)root.Children[new YamlScalarNode("actions")]).Children.Cast<YamlMappingNode>()
                .Select(a => (a.Tag.Value.Trim('!', ':'), a)).ToList();
        }

        static string S(YamlMappingNode m, string key) =>
            m.Children.TryGetValue(new YamlScalarNode(key), out var v) ? ((YamlScalarNode)v).Value : null;

        [Fact]
        public void Validate_AcceptsConsistentText()
        {
            var cat = Cat(T("a", "network", "seguro"), T("b", "services-print", "competitivo", "medium"));
            Assert.Empty(PlaybookGenerator.Validate(cat, Text(("network", "review"), ("services-print", "review"))));
        }

        [Fact]
        public void Validate_FlagsMissingGroupText()
        {
            var cat = Cat(T("a", "network", "seguro"));
            var errors = PlaybookGenerator.Validate(cat, Text(("unused", "review")));
            Assert.Contains(errors, e => e.Contains("network"));
            Assert.Contains(errors, e => e.Contains("unused"));
        }

        [Fact]
        public void Validate_FlagsMixedOptIn()
        {
            var cat = Cat(T("a", "network", "seguro"), T("b", "network", "seguro", optIn: true));
            Assert.Contains(PlaybookGenerator.Validate(cat, Text(("network", "review"))), e => e.Contains("network") && e.Contains("opt-in"));
        }

        [Fact]
        public void Validate_FlagsHighRiskInReview()
        {
            var cat = Cat(T("mitigations-off", "cpu", "extremo", "high"));
            Assert.Contains(PlaybookGenerator.Validate(cat, Text(("cpu", "review"))), e => e.Contains("mitigations-off"));
            Assert.Empty(PlaybookGenerator.Validate(cat, Text(("cpu", "extremo"))));
        }

        [Fact]
        public void Validate_RejectsGroupNamedConfirm()
        {
            var cat = Cat(T("a", "confirm", "seguro"));
            Assert.Contains(PlaybookGenerator.Validate(cat, Text(("confirm", "review"))), e => e.Contains("'confirm'") && e.Contains("reserved"));
        }

        [Fact]
        public void Validate_RequiresTorneoTamperProtectionLines()
        {
            var cat = Cat(T("a", "network", "seguro"));
            var text = Text(("network", "review"));
            text.Pages["torneo"].TopLine = null;
            text.Pages["torneo"].BottomLine = null;
            text.Pages["torneo"].Link = " ";
            var errors = PlaybookGenerator.Validate(cat, text);
            Assert.Contains(errors, e => e.Contains("pages.torneo.top-line"));
            Assert.Contains(errors, e => e.Contains("pages.torneo.bottom-line"));
            Assert.Contains(errors, e => e.Contains("pages.torneo.link"));
        }

        [Fact]
        public void Validate_FlagsGroupBelowItsPage()
        {
            var cat = Cat(T("a", "cpu", "competitivo"));
            Assert.Contains(PlaybookGenerator.Validate(cat, Text(("cpu", "extremo"))), e => e.Contains("cpu"));
        }

        [Fact]
        public void Generate_ConfHasRequiredFieldsAndBuilds()
        {
            var g = PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), Text(("network", "review")), "es", "1.2.3");
            var root = XDocument.Parse(g.Conf).Root;
            Assert.Equal("Playbook", root.Name.LocalName);
            Assert.Equal("OpTicX", (string)root.Element("Name")); // AME Wizard refused "OpTicXoptimizer" as too long; Atlas uses "AtlasOS"
            foreach (var f in new[] { "Username", "UniqueId", "ShortDescription", "Title", "Description", "Details" })
                Assert.False(string.IsNullOrEmpty((string)root.Element(f)), f);
            Assert.Equal("title es", (string)root.Element("Title"));
            Assert.Equal("1.2.3", (string)root.Element("Version"));
            Assert.Equal(new[] { "19045", "22631", "26100", "26200", "26300" }, root.Element("SupportedBuilds").Elements().Select(e => e.Value));
            Assert.Equal(new[] { "NoPendingUpdates", "PluggedIn" }, root.Element("Requirements").Elements().Select(e => e.Value));
            foreach (var bad in new[] { "DefenderToggled", "DefenderDisabled", "NoAntivirus", "PasswordSet", "Overhaul" })
                Assert.DoesNotContain(bad, g.Conf);
        }

        [Fact]
        public void Generate_PagesDependOnProfile()
        {
            var cat = Cat(T("a", "network", "seguro"), T("b", "services-print", "competitivo", "medium"));
            var d = XDocument.Parse(PlaybookGenerator.Generate(cat, Text(("network", "review"), ("services-print", "review")), "en", "1").Conf);
            var page = Option(d, "comp-services-print").Parent.Parent;
            Assert.Equal("CheckboxPage", page.Name.LocalName);
            Assert.Equal("profile-competitivo", (string)page.Attribute("DependsOn"));
            Assert.Equal("services-print en", (string)Option(d, "comp-services-print").Element("Text"));
            Assert.Null(Option(d, "seg-services-print"));
            Assert.NotNull(Option(d, "seg-network"));
            Assert.Empty(d.Descendants("RadioPage"));
            var radios = d.Descendants("RadioImagePage").ToList();
            Assert.Equal(2, radios.Count);
            Assert.All(radios, r => Assert.InRange(r.Descendants("RadioImageOption").Count(), 2, 4)); // AME Wizard refuses more than 4
            Assert.Equal("profile-seguro", (string)radios[0].Attribute("DefaultOption"));
            Assert.Null(radios[0].Attribute("DependsOn"));
            Assert.Equal(new[] { "profile-seguro", "profile-competitivo", "profile-extremo", "profile-max" }, radios[0].Descendants("Name").Select(n => n.Value));
            Assert.Equal("more en", (string)radios[0].Descendants("RadioImageOption").Last().Element("Text"));
            // The buttons show only the name; the long text opens the profile's first page.
            Assert.Equal("competitivo en", (string)radios[0].Descendants("RadioImageOption").ElementAt(1).Element("Text"));
            Assert.Equal("competitivo en", (string)page.Element("TopLine").Attribute("Text"));
            Assert.Equal("profile top en", (string)radios[0].Element("TopLine").Attribute("Text"));
            Assert.Equal("progress en", (string)d.Root.Element("ProgressText"));
            Assert.Equal("profile-max", (string)radios[1].Attribute("DependsOn"));
            Assert.Equal("profile-torneo", (string)radios[1].Attribute("DefaultOption"));
            Assert.Equal("max en", (string)radios[1].Attribute("Description"));
            Assert.Equal(new[] { "profile-torneo", "profile-hardcore" }, radios[1].Descendants("Name").Select(n => n.Value));
            Assert.All(d.Descendants("CheckboxPage"), p => Assert.NotEmpty(p.Descendants("CheckboxOption")));
        }

        [Fact]
        public void Generate_SplitsPagesAtMax()
        {
            var names = Enumerable.Range(1, 8).Select(i => "g" + i).ToArray();
            var cat = Cat(names.Select(n => T(n, n, "seguro")).ToArray());
            var d = XDocument.Parse(PlaybookGenerator.Generate(cat, Text(names.Select(n => (n, "review")).ToArray()), "es", "1").Conf);
            var pages = d.Descendants("CheckboxPage").Where(p => (string)p.Attribute("DependsOn") == "profile-seguro").ToList();
            Assert.Equal(new[] { 3, 4, 1 }, pages.Select(p => p.Descendants("CheckboxOption").Count()));
            Assert.All(pages, p => Assert.Equal("review es", (string)p.Attribute("Description")));
            Assert.Equal(new[] { true, false, false }, pages.Select(p => p.Element("TopLine") != null));
        }

        // What AME checks in an image button: a file in Images, and two different #RRGGBB colours, neither black nor white.
        [Fact]
        public void Generate_ProfileButtons_HaveDrawingAndColoursAmeAccepts()
        {
            var d = XDocument.Parse(PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), Text(("network", "review")), "es", "1").Conf);
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            var art = Path.Combine(dir.FullName, "assets", "brand", "playbook");
            var buttons = d.Descendants("RadioImageOption").ToList();
            Assert.Equal(6, buttons.Count);
            foreach (var b in buttons)
            {
                Assert.True(File.Exists(Path.Combine(art, (string)b.Element("FileName") + ".png")), (string)b.Element("FileName"));
                string top = (string)b.Element("GradientTopColor"), bottom = (string)b.Element("GradientBottomColor");
                Assert.NotEqual(top, bottom);
                Assert.All(new[] { top, bottom }, c => { Assert.Matches("^#[0-9A-F]{6}$", c); Assert.DoesNotContain(c, new[] { "#000000", "#FFFFFF" }); });
            }
        }

        [Fact]
        public void Generate_PagesWithLinesHoldFewerOptions()
        {
            var names = Enumerable.Range(1, 5).Select(i => "t" + i).ToArray();
            var cat = Cat(names.Select(n => T(n, n, "torneo", "medium")).ToArray());
            var d = XDocument.Parse(PlaybookGenerator.Generate(cat, Text(names.Select(n => (n, "torneo")).ToArray()), "es", "1").Conf);
            // AME Wizard: a CheckboxPage with a TopLine and a BottomLine takes at most 2 options; one line, at most 3.
            Assert.All(d.Descendants("CheckboxPage"), p =>
                Assert.True(p.Descendants("CheckboxOption").Count() <= 4 - (p.Element("TopLine") == null ? 0 : 1) - (p.Element("BottomLine") == null ? 0 : 1)));
            var tor = d.Descendants("CheckboxPage").Where(p => (string)p.Attribute("DependsOn") == "profile-torneo").ToList();
            Assert.Equal(new[] { 2, 2, 1 }, tor.Select(p => p.Descendants("CheckboxOption").Count()));
        }

        [Fact]
        public void Generate_OptInUnchecked()
        {
            var cat = Cat(T("a", "network", "seguro"), T("b", "usb-power", "torneo", "medium", optIn: true));
            var d = XDocument.Parse(PlaybookGenerator.Generate(cat, Text(("network", "review"), ("usb-power", "torneo")), "es", "1").Conf);
            Assert.Equal("false", (string)Option(d, "tor-usb-power").Attribute("IsChecked"));
            Assert.Equal("false", (string)Option(d, "hc-usb-power").Attribute("IsChecked"));
            Assert.Equal("true", (string)Option(d, "seg-network").Attribute("IsChecked"));
            var page = Option(d, "tor-usb-power").Parent.Parent;
            Assert.Equal("torneo es", (string)page.Attribute("Description"));
            Assert.Equal("tor top es", (string)page.Element("TopLine").Attribute("Text"));
            Assert.Equal("windowsdefender://threatsettings", (string)page.Element("BottomLine").Attribute("Link"));
        }

        [Fact]
        public void Generate_HardcorePrepareNeedsConfirm()
        {
            var g = PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), Text(("network", "review")), "es", "1");
            var line = g.MainYml.Split('\n').Single(l => l.Contains("--prepare --profile hardcore"));
            Assert.Contains("option: 'hc-confirm'", line);
            Assert.DoesNotContain("profile-hardcore", line);
            var d = XDocument.Parse(g.Conf);
            var confirm = Option(d, "hc-confirm");
            Assert.Equal("false", (string)confirm.Attribute("IsChecked"));
            Assert.Equal("profile-hardcore", (string)confirm.Parent.Parent.Attribute("DependsOn"));
            Assert.Same(confirm.Parent.Parent, d.Descendants("CheckboxPage").Last());
        }

        [Fact]
        public void Generate_HardcorePrepareRunsBeforeOtherPrepares()
        {
            var g = PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), Text(("network", "review")), "es", "1");
            var prepares = Actions(g.MainYml).Where(a => a.tag == "run").Select(a => S(a.body, "args")).Where(a => a.StartsWith("--prepare")).ToList();
            Assert.Equal(5, prepares.Count);
            Assert.Equal("--prepare --profile hardcore", prepares[0]); // the radio's prepare runs later and wins
            Assert.Equal("--prepare --profile torneo", prepares[1]); // a stale second-page choice loses to the first page
        }

        [Theory]
        [InlineData("es")]
        [InlineData("en")]
        public void Generate_BootGuardAfterBegin_AndFinishWithLang_BothLogOnly(string lang)
        {
            var g = PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), Text(("network", "review")), lang, "1");
            var runs = Actions(g.MainYml).Where(a => a.tag == "run").Select(a => a.body).ToList();
            var guard = runs.Single(r => S(r, "args") == "--boot-guard");
            Assert.Equal(runs.FindIndex(r => S(r, "args") == "--begin") + 1, runs.IndexOf(guard));
            Assert.False(guard.Children.ContainsKey(new YamlScalarNode("option")));
            Assert.Equal("log", S((YamlMappingNode)guard.Children[new YamlScalarNode("handleExitCodes")], "!0"));
            var fin = runs.Last();
            Assert.Equal("--finish --lang " + lang, S(fin, "args"));
            Assert.Equal("log", S((YamlMappingNode)fin.Children[new YamlScalarNode("handleExitCodes")], "!0"));
            Assert.DoesNotContain("Overhaul", g.Conf);
            // The wallpaper box: its own checked page, read by --want-wallpaper right before --finish.
            var want = runs[runs.Count - 2];
            Assert.Equal("--want-wallpaper", S(want, "args"));
            Assert.Equal(PlaybookGenerator.WallpaperOption, S(want, "option"));
            var page = System.Xml.Linq.XDocument.Parse(g.Conf).Descendants("CheckboxPage").Single(p => p.Descendants("Name").Any(n => n.Value == PlaybookGenerator.WallpaperOption));
            Assert.Null(page.Attribute("DependsOn"));
            Assert.Equal("true", (string)page.Descendants("CheckboxOption").Single().Attribute("IsChecked"));
        }

        [Fact]
        public void Generate_AllRunsElevatedFromExecutables()
        {
            var cat = Cat(T("a", "network", "seguro"), T("b", "services-print", "competitivo", "medium"));
            var actions = Actions(PlaybookGenerator.Generate(cat, Text(("network", "review"), ("services-print", "review")), "en", "1").MainYml);
            var runs = actions.Where(a => a.tag == "run").Select(a => a.body).ToList();
            Assert.All(runs, r =>
            {
                Assert.Equal("OpTicX.Cli.exe", S(r, "exe"));
                Assert.Equal("currentUserElevated", S(r, "runas"));
                Assert.Equal("true", S(r, "exeDir"));
            });
            var args = runs.Select(r => S(r, "args")).ToList();
            Assert.Equal(new[] { "--install", "--begin", "--boot-guard" }, args.Take(3));
            Assert.Equal("--finish --lang en", args.Last());
            Assert.Equal(1 + 1 + 1 + 5 + 5 + 4 + 1 + 1, runs.Count); // install, begin, boot-guard, 5 prepares, network x5, print x4, want-wallpaper, finish
            Assert.Equal("writeStatus", actions[0].tag);
            Assert.Equal("halt", S((YamlMappingNode)runs[0].Children[new YamlScalarNode("handleExitCodes")], "!0"));
            var apply = runs.Single(r => S(r, "args") == "--apply-group services-print --profile competitivo");
            Assert.Equal("comp-services-print", S(apply, "option"));
            Assert.Equal("log", S((YamlMappingNode)apply.Children[new YamlScalarNode("handleExitCodes")], "1"));
            Assert.Equal("profile-torneo", S(runs.Single(r => S(r, "args") == "--prepare --profile torneo"), "option"));
            Assert.Contains(actions, a => a.tag == "writeStatus" && S(a.body, "status") == "Applying competitivo en");
        }

        [Fact]
        public void Generate_EscapesXmlAndYaml()
        {
            const string nasty = "Tom & \"Jerry\" <x> l'été ñá";
            var text = Text(("network", "review"));
            text.Groups["network"].Text = new LocalizedText { Es = nasty, En = nasty };
            text.Status.Install = new LocalizedText { Es = nasty, En = nasty };
            var g = PlaybookGenerator.Generate(Cat(T("a", "network", "seguro")), text, "es", "1");
            Assert.Equal(nasty, (string)Option(XDocument.Parse(g.Conf), "seg-network").Element("Text"));
            Assert.Equal(nasty, S(Actions(g.MainYml)[0].body, "status"));
        }

        [Fact]
        public void AppOnlyGroups_NeedNoTextAndNeverShow()
        {
            var appOnly = T("wifi-off", "wifi", "seguro");
            appOnly.Profiles = new List<string>();
            var cat = Cat(T("a", "network", "seguro"), appOnly);
            var text = Text(("network", "review"));
            Assert.Empty(PlaybookGenerator.Validate(cat, text));
            var g = PlaybookGenerator.Generate(cat, text, "es", "1");
            Assert.DoesNotContain("wifi", g.Conf);
            Assert.DoesNotContain("wifi", g.MainYml);
        }

        [Fact]
        public void RealPlaybookText_ValidatesAgainstRealCatalog()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var cat = CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog"));
            var text = PlaybookText.Load(Path.Combine(dir.FullName, "catalog-notes", "playbook.yml"));
            Assert.Empty(PlaybookGenerator.Validate(cat, text));
            Assert.True(System.Guid.TryParse(text.UniqueId, out _));
            foreach (var page in text.Pages.Values.Prepend(text.ProfilePage))
                foreach (var lang in new[] { "es", "en" })
                    Assert.True(PlaybookText.Get(page.Description, lang).Length <= 85, PlaybookText.Get(page.Description, lang));
            foreach (var lang in new[] { "es", "en" })
            {
                var g = PlaybookGenerator.Generate(cat, text, lang, "0.1.0");
                XDocument.Parse(g.Conf);
                Assert.NotEmpty(Actions(g.MainYml));
            }
        }
    }
}
