using System;
using System.IO;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Wallpaper;

namespace OpTicX.App.ViewModels
{
    // Ajustes → Personalización de Windows: the OpTicX wallpaper, the user's previous one and "keep my wallpaper".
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
            if (loc != null) loc.LanguageChanged += (s, e) => Refresh();
        }

        public ICommand ApplyWallpaper => apply;
        public ICommand RestoreWallpaper => restore;

        public string PreviewPath
        {
            get { var p = Path.Combine(sourceDir, WallpaperStore.FileName(1920, 1080)); return File.Exists(p) ? p : null; }
        }

        public string StatusText => T(store.IsOursActive ? "Wall.StatusOurs" : "Wall.StatusOther")
            + (store.HasBackup ? " " + T("Wall.BackupAvailable") : "");

        public string ScreenText
        {
            get
            {
                var s = store.PickForScreen();
                return string.Format(T("Wall.Screen"), s.W + "×" + s.H);
            }
        }

        public bool KeepCustom
        {
            get => store.KeepCustom;
            set { try { store.KeepCustom = value; } catch (Exception e) { toast(e.Message); } Refresh(); }
        }

        string T(string k) => loc?.Text(k) ?? k;

        void Apply()
        {
            var r = store.Apply(sourceDir);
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
