using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tools;

namespace OpTicX.App.ViewModels
{
    public class FirstBootItem : ObservableObject
    {
        bool isChecked, enabled = true;
        public string Name { get; set; }
        public string What { get; set; }
        public bool IsChecked { get => isChecked; set => Set(ref isChecked, value); }
        /// <summary>Not on the ISO: it is left out while there is no connection.</summary>
        public bool NeedsInternet { get; set; }
        public bool Enabled { get => enabled; set { if (Set(ref enabled, value) && !value) IsChecked = false; } }
        public Func<string> Run { get; set; } // null = done; else why not
    }

    // Choices of the first sign-in after an OpTicX ISO install. Nothing runs until RunAsync, which the user starts.
    public class FirstBootViewModel : ObservableObject
    {
        // Game runtimes come checked: almost every game asks for them. The rest is the user's pick.
        static readonly string[] Runtimes = { "Microsoft.VCRedist.2015+.x64", "Microsoft.VCRedist.2015+.x86", "Microsoft.DirectX" };
        static readonly string[] Apps = { "RARLab.WinRAR", "Guru3D.Afterburner", "Valve.Steam", "Discord.Discord" };
        static readonly string[] Options = { "defender-realtime-off", "wu-off" };

        readonly CliContext ctx;
        readonly Localizer loc;
        readonly Func<string, bool, string, Action<string, double>, Task<int>> applyProfile; // profile, laptop, disk, progress (text, 0 to 1) -> number of settings that failed
        readonly Func<Action, Task> scheduler;
        string step = "", detail, chosen;
        double within;
        bool applyChecked = true, laptop;

        public FirstBootViewModel(CliContext ctx, Localizer loc, string profile, bool laptop, string disk, Func<string, bool, string, Action<string, double>, Task<int>> applyProfile, Func<Action, Task> scheduler = null)
        {
            this.loc = loc; this.applyProfile = applyProfile; this.scheduler = scheduler ?? (a => Task.Run(a));
            this.ctx = ctx; Picked = Profile = profile; this.laptop = laptop; Disk = disk == "hdd" || disk == "nvme" ? disk : disk == "usb" ? "flash" : "ssd"; // Windows reports SD cards with the USB ones
            Programs = Runtimes.Concat(Apps)
                .Select(id => ctx.Programs?.Items.FirstOrDefault(p => p.Id == id)).Where(p => p != null)
                .Select(p => new FirstBootItem { Name = p.Name, What = loc.Pick(p.What) + (ctx.Winget?.NeedsInternet(p.Id) != false ? " " + loc.Text("FirstBoot.NeedsInternet") : ""), NeedsInternet = ctx.Winget?.NeedsInternet(p.Id) != false, IsChecked = Runtimes.Contains(p.Id), Run = () => Install(ctx, p.Id) })
                .ToList();
            // A retired option (undo-only) cannot be applied, so it is not offered.
            Settings = Options
                .Select(id => ctx.Catalog?.Tweaks.FirstOrDefault(t => t.Id == id)).Where(t => t != null && t.Conditions?.Contains("undo-only") != true)
                .Select(t => new FirstBootItem { Name = loc.Pick(t.Name), What = loc.Pick(t.Tradeoff), Run = () => ctx.Engine.Apply(t) ? null : "skipped" })
                .ToList();
            if (ctx.Registry == null) { Menus = new FirstBootItem[0]; return; }
            Walls = new WallpaperGallery(ctx.WallpaperSource ?? "", WallpaperGallery.WindowsWeb, loc.Text, 480, true);
            var menu = new DesktopMenu(ctx.Registry, System.Reflection.Assembly.GetExecutingAssembly().Location);
            Menus = new[]
            {
                new FirstBootItem { Name = loc.Text("Menu.Name"), What = loc.Text("Menu.What"), IsChecked = true, Run = () => { menu.Set(true, loc.Text); return null; } },
                new FirstBootItem { Name = loc.Text("Menu.Full"), What = loc.Text("Menu.FullWhat"), Run = () => { menu.SetFull(true); return null; } },
            };
        }

        /// <summary>The one chosen in the installer's list.</summary>
        public string Picked { get; }
        public string Profile { get => chosen; set => chosen = value; }
        public string ProfileName => ProfileNames.Label(Profile, loc.Language);
        public string NameOf(string profile) => ProfileNames.Label(profile, loc.Language);
        public IReadOnlyList<FirstBootItem> Menus { get; }
        public bool HasLook => ctx.Registry != null;
        public WallpaperGallery Walls { get; }
        public bool Light { get; set; }
        public bool StartLeft { get; set; }
        /// <summary>How much of the work is done, 0 to 1.</summary>
        public double Done => Total == 0 ? 0 : Math.Min(1, (Math.Max(At - 1, 0) + within) / Total);
        public IReadOnlyList<FirstBootItem> Programs { get; }
        public IReadOnlyList<FirstBootItem> Settings { get; }
        public bool ApplyProfile { get => applyChecked; set => Set(ref applyChecked, value); }
        /// <summary>Laptop: the profile goes without the settings that use more battery or give more heat.</summary>
        public bool Laptop { get => laptop; set => Set(ref laptop, value); }
        /// <summary>What Windows is on: hdd, ssd, m2, nvme or flash. Windows cannot tell an M.2 SATA drive from any other SSD.</summary>
        public string Disk { get; set; }
        /// <summary>Position in the work, 1 to Total.</summary>
        public int At { get; private set; }
        public int Total => Programs.Concat(Settings).Concat(Menus).Count(i => i.IsChecked) + (HasLook ? 1 : 0) + (ApplyProfile ? 1 : 0);
        public string Step { get => step; private set { within = 0; Set(ref step, value); } }
        /// <summary>Which of the profile's settings it is on; null outside the profile. May change from another thread.</summary>
        public string Detail { get => detail; private set => Set(ref detail, value); }
        /// <summary>Names of what could not be done.</summary>
        public List<string> Failed { get; } = new List<string>();

        // Programs first: they need the network and Windows as it came. The profile goes last because it changes the most.
        public async Task RunAsync()
        {
            foreach (var i in Programs.Where(i => i.IsChecked)) await One(i, "FirstBoot.Installing");
            foreach (var i in Settings.Where(i => i.IsChecked)) await One(i, "FirstBoot.Applying");
            foreach (var i in Menus.Where(i => i.IsChecked)) await One(i, "FirstBoot.Applying");
            if (HasLook) await One(new FirstBootItem { Name = loc.Text("FirstBoot.Look"), Run = Look }, "FirstBoot.Applying");
            ctx.Winget?.Offline?.Remove();
            if (!ApplyProfile) return;
            At++; Step = string.Format(loc.Text("FirstBoot.Applying"), ProfileName);
            try { if (await applyProfile(Profile, Laptop, Disk, (t, d) => { within = d; Detail = t; }) > 0) Failed.Add(ProfileName); }
            catch (Exception) { Failed.Add(ProfileName); }
        }

        // The same values as Settings > Personalization, which changes them back.
        string Look()
        {
            const string theme = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            foreach (var n in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" }) ctx.Registry.SetValue(theme, n, Light ? 1 : 0, Microsoft.Win32.RegistryValueKind.DWord);
            ctx.Registry.SetValue(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", StartLeft ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
            if (Walls.Picked.Id == WallpaperItem.Windows || ctx.Wallpaper == null) return null;
            var r = Walls.Picked.Apply(ctx.Wallpaper, ctx.WallpaperSource);
            return r == OpTicX.Engine.Wallpaper.WallpaperResult.Applied || r == OpTicX.Engine.Wallpaper.WallpaperResult.Kept ? null : "wallpaper";
        }

        // On a new user winget may finish registering after the app has started: look for it again.
        static string Install(CliContext ctx, string id)
        {
            if (ctx.Winget?.Available == false && ctx.Registry != null)
                ctx.Winget = new Winget(new ProcessRunner(3600000), Winget.FindExe(ctx.Registry, System.IO.File.Exists)) { Offline = ctx.Winget.Offline };
            return ctx.Winget == null ? "missing" : ctx.Winget.Install(id);
        }

        async Task One(FirstBootItem i, string text)
        {
            At++; Step = string.Format(loc.Text(text), i.Name);
            string error = null;
            await scheduler(() => { try { error = i.Run(); } catch (Exception e) { error = e.Message; } });
            within = 1;
            if (error != null) Failed.Add(i.Name);
        }
    }
}
