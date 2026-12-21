using System;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Wallpaper;

namespace OpTicX.App.ViewModels
{
    // Ajustes → Personalización de Windows: the wallpaper gallery, the user's previous one and "keep my wallpaper".
    public class PersonalizationViewModel : ObservableObject
    {
        readonly WallpaperStore store;
        readonly string sourceDir;
        readonly Localizer loc;
        readonly Action<string> toast;
        readonly RelayCommand apply, restore;

        public PersonalizationViewModel(WallpaperStore store, string sourceDir, Localizer loc, Action<string> toast)
        {
            this.store = store; this.sourceDir = sourceDir; this.loc = loc; this.toast = toast ?? (_ => { });
            apply = new RelayCommand(_ => Apply(), _ => !store.KeepCustom);
            restore = new RelayCommand(_ => Restore(), _ => store.HasBackup);
            Walls = new WallpaperGallery(sourceDir ?? "", WallpaperGallery.WindowsWeb, T, 240, false);
            Walls.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(WallpaperGallery.Picked)) Raise(nameof(ScreenText)); };
            if (loc != null) loc.LanguageChanged += (s, e) => { Walls.Say(T); Refresh(); };
        }

        public ICommand ApplyWallpaper => apply;
        public ICommand RestoreWallpaper => restore;

        /// <summary>The button applies the one picked in it.</summary>
        public WallpaperGallery Walls { get; }

        public string StatusText => T(store.IsOursActive ? "Wall.StatusOurs" : "Wall.StatusOther")
            + (store.HasBackup ? " " + T("Wall.BackupAvailable") : "");

        public string ScreenText
        {
            get
            {
                if (Walls.Picked.Id != WallpaperItem.Ours) return Walls.Picked.Name;
                var s = store.PickForScreen();
                return string.Format(T("Wall.Screen"), s.W + "×" + s.H);
            }
        }

        public bool KeepCustom
        {
            get => store.KeepCustom;
            set { try { store.KeepCustom = value; } catch (Exception e) { toast(e.Message); } Refresh(); }
        }

        public OpTicX.Engine.Tools.DesktopMenu Menu { get; set; }
        public bool HasMenu => Menu != null;
        public bool ExtendedMenu { get => Menu?.IsOn == true; set => Try(() => Menu.Set(value, T), nameof(ExtendedMenu)); }
        public bool FullMenu { get => Menu?.IsFull == true; set => Try(() => Menu.SetFull(value), nameof(FullMenu)); }
        void Try(Action a, string name) { try { a(); } catch (Exception e) { toast(e.Message); } Raise(name); }

        string T(string k) => loc?.Text(k) ?? k;

        void Apply()
        {
            var r = Walls.Picked.Apply(store, sourceDir);
            toast(T("Wall.Result." + r));
            Refresh();
        }

        void Restore()
        {
            var r = store.Restore();
            toast(T("Wall.Restore." + r));
            Refresh();
        }

        void Refresh()
        {
            Raise(nameof(StatusText)); Raise(nameof(KeepCustom)); Raise(nameof(ScreenText));
            apply.RaiseCanExecuteChanged(); restore.RaiseCanExecuteChanged();
        }
    }
}
