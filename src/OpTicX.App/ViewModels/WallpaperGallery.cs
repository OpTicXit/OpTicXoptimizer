using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Wallpaper;

namespace OpTicX.App.ViewModels
{
    // The wallpapers by category (welcome and Settings): one category on screen at a time.
    // OpTicX's own, the free ones next to the app (assets/wallpapers/CREDITS.txt), one of the user's, and Windows' own dark ones, used from where Windows keeps them.
    public class WallpaperGallery : ObservableObject
    {
        const string Base = "windows", Web = "web:"; // Web: from Windows' folder instead of the app's
        static readonly Dictionary<string, string[]> Pictures = new Dictionary<string, string[]>
        {
            [Base] = new[] { @"web:Wallpaper\Windows\img19", @"web:Wallpaper\ThemeA\img20", @"web:Wallpaper\ThemeA\img21", @"web:Wallpaper\ThemeA\img22", @"web:Wallpaper\ThemeA\img23", @"web:Wallpaper\ThemeB\img24", @"web:Wallpaper\ThemeB\img25", @"web:Wallpaper\ThemeB\img26", @"web:Wallpaper\ThemeB\img27", @"web:Screen\img102" },
            ["anime"] = new[] { "anime-guadana", "anime-lluvia", "anime-cyberpunk", "anime-bar", "anime-angel", "anime-guerrera", "anime-fuego", "anime-reina", "anime-driade", "anime-steampunk", "anime-lago", "anime-ciudad" },
            ["juegos"] = new[] { "gamer-synthwave", "gamer-pixel", "fantasia-castillo", "fantasia-dragon", "fantasia-flauta", "fantasia-tesoro", "fantasia-rayo", "fantasia-piratas", "fantasia-fortaleza", "fantasia-casa", "fantasia-bosque", "fantasia-islas" },
            ["paisajes"] = new[] { "bosque-oscuro", "bosque-niebla", "bosque-rayos", "aurora-bosque", "aurora-mar", "via-lactea", "estrellas", "cima-atardecer", "lago-atardecer", "playa-atardecer", "costa-atardecer", "lago-montana" },
        };

        readonly int width;
        readonly List<WallpaperItem> all;
        WallpaperGroup group;
        WallpaperItem picked;

        /// <param name="width">Pixels of the small copies.</param>
        /// <param name="keep">Also offers leaving the wallpaper Windows comes with.</param>
        public WallpaperGallery(string sourceDir, string windowsWeb, Func<string, string> text, int width, bool keep)
        {
            this.width = width;
            all = new List<WallpaperItem> { new WallpaperItem(WallpaperItem.Ours, Path.Combine(sourceDir, WallpaperStore.FileName(1920, 1080)), Base, width) };
            if (keep) all.Add(new WallpaperItem(WallpaperItem.Windows, Path.Combine(windowsWeb, @"Wallpaper\Windows\img0.jpg"), Base, width));
            foreach (var g in Pictures)
                all.AddRange(g.Value.Select(n => new WallpaperItem(Path.GetFileName(n), n.StartsWith(Web) ? Path.Combine(windowsWeb, n.Substring(Web.Length) + ".jpg")
                    : Path.Combine(sourceDir, "gallery", n + (n == "gamer-pixel" ? ".png" : ".jpg")), g.Key, width)).Where(i => File.Exists(i.Path)));
            Groups = Pictures.Keys.Where(k => all.Any(i => i.Group == k)).Select(k => new WallpaperGroup(k)).ToList();
            group = Groups[0]; picked = all[0];
            Say(text);
        }

        public static string WindowsWeb => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web");
        public IReadOnlyList<WallpaperItem> All => all;
        public IReadOnlyList<WallpaperGroup> Groups { get; }
        /// <summary>The user's own picture is in every category.</summary>
        public IReadOnlyList<WallpaperItem> Shown => all.Where(i => i.Group == null || i.Group == group.Id).ToList();
        // A list whose items change sends null: neither the category nor the choice is lost for that.
        public WallpaperGroup Group { get => group; set { if (value != null && Set(ref group, value)) Refresh(); } }
        public WallpaperItem Picked { get => picked; set { if (value != null) Set(ref picked, value); } }
        public string Title { get; private set; }
        public string OwnText { get; private set; }

        void Refresh() { Raise(nameof(Shown)); Raise(nameof(Picked)); }

        public void Say(Func<string, string> text)
        {
            Title = text("FirstBoot.Wall"); OwnText = text("Wall.Own"); Raise(nameof(Title)); Raise(nameof(OwnText));
            foreach (var g in Groups) g.Say(text);
            foreach (var i in all) i.Say(text);
        }

        /// <summary>Shows and picks a picture of the user's, in place of the one before.</summary>
        public void AddOwn(string path)
        {
            all.RemoveAll(i => i.Id == WallpaperItem.Own);
            var item = new WallpaperItem(WallpaperItem.Own, path, null, width); item.Say(null);
            all.Insert(0, item); picked = item;
            Refresh();
        }
    }

    public class WallpaperGroup : ObservableObject
    {
        public WallpaperGroup(string id) { Id = id; }
        public string Id { get; }
        public string Name { get; private set; }
        public void Say(Func<string, string> text) { Name = text("Wall.Group." + Id); Raise(nameof(Name)); }
        public override string ToString() => Name;
    }
}
