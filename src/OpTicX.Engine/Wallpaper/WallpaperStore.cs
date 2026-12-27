using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Wallpaper
{
    public interface IDesktopWallpaper
    {
        // SystemParametersInfo(SPI_SETDESKWALLPAPER); false when Windows refused.
        bool Set(string path);
        // Primary screen in physical pixels; (0,0) when unknown.
        (int Width, int Height) PrimaryScreen();
    }

    public enum WallpaperResult { Applied, Kept, Missing, Failed }
    public enum RestoreResult { NoBackup, Restored, Failed, Skipped }

    // The OpTicX wallpaper, the user's previous one and the "keep my wallpaper" choice, all in the per-user folder.
    public class WallpaperStore
    {
        public const string DesktopKey = @"HKCU\Control Panel\Desktop";
        public const string FillStyle = "10";
        public static readonly string DefaultUserDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer");
        public static readonly string DefaultTranscoded = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes", "TranscodedWallpaper");
        public static readonly (int W, int H)[] Sizes = { (1920, 1080), (2560, 1440), (3840, 2160) }; // smallest first
        public static string FileName(int w, int h) => "OpTicX-wallpaper-" + w + "x" + h + ".jpg";

        readonly IRegistry _reg;
        readonly IDesktopWallpaper _desktop;
        readonly string _userDir, _transcoded;
        readonly Action<string> _log;

        public WallpaperStore(IRegistry registry, IDesktopWallpaper desktop, string userDir, string transcodedPath, Action<string> log = null)
        {
            _reg = registry; _desktop = desktop; _userDir = userDir; _transcoded = transcodedPath; _log = log ?? (_ => { });
        }

        public static WallpaperStore CreateDefault(Action<string> log) =>
            new WallpaperStore(new WindowsRegistry(), new WindowsDesktopWallpaper(), DefaultUserDir, DefaultTranscoded, log);

        public string WallpaperDir => Path.Combine(_userDir, "wallpaper");
        string BackupDir => Path.Combine(_userDir, "wallpaper-backup");
        string BackupFile => Path.Combine(BackupDir, "previous.txt");
        string BackupImage => Path.Combine(BackupDir, "previous-wallpaper.jpg");
        string SettingsFile => Path.Combine(_userDir, "settings.txt");

        public bool HasBackup => File.Exists(BackupFile);
        string Current => _reg.GetValue(DesktopKey, "WallPaper") as string ?? "";
        public bool IsOursActive => Current.StartsWith(WallpaperDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        // settings.txt: key=value lines shared by the app and the CLI.
        public bool KeepCustom
        {
            get => ReadSettings().TryGetValue("keep-wallpaper", out var v) && v == "1";
            set
            {
                var s = ReadSettings();
                s["keep-wallpaper"] = value ? "1" : "0";
                Directory.CreateDirectory(_userDir);
                SafeFile.WriteLines(SettingsFile, s.Select(kv => kv.Key + "=" + kv.Value));
            }
        }

        Dictionary<string, string> ReadSettings()
        {
            var d = new Dictionary<string, string>();
            try
            {
                if (File.Exists(SettingsFile))
                    foreach (var line in File.ReadAllLines(SettingsFile))
                    {
                        var i = line.IndexOf('=');
                        if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
            }
            catch { }
            return d;
        }

        // The smallest size that covers the screen; the largest when none does or the screen is unknown.
        public static (int W, int H) Pick((int Width, int Height) screen)
        {
            foreach (var s in Sizes)
                if (s.W >= screen.Width && s.H >= screen.Height && screen.Width > 0) return s;
            return Sizes[Sizes.Length - 1];
        }

        public (int W, int H) PickForScreen() => Pick(_desktop.PrimaryScreen());

        /// Copies the previous wallpaper (unless it is already ours), then sets the OpTicX one from sourceDir.
        public WallpaperResult Apply(string sourceDir, bool force = false)
        {
            if (KeepCustom && !force) { _log("wallpaper | kept (keep-wallpaper)"); return WallpaperResult.Kept; }
            var size = PickForScreen();
            if (Sizes.Any(s => !File.Exists(Path.Combine(sourceDir, FileName(s.W, s.H)))))
            {
                _log("wallpaper | missing files in " + sourceDir);
                return WallpaperResult.Missing;
            }
            return Set(Sizes.Select(s => Path.Combine(sourceDir, FileName(s.W, s.H))), FileName(size.W, size.H));
        }

        /// Any other picture: copied to the per-user folder too, so it is undone like the OpTicX one.
        public WallpaperResult ApplyPicture(string path)
        {
            if (KeepCustom) { _log("wallpaper | kept (keep-wallpaper)"); return WallpaperResult.Kept; }
            if (!File.Exists(path)) { _log("wallpaper | missing " + path); return WallpaperResult.Missing; }
            return Set(new[] { path }, Path.GetFileName(path));
        }

        WallpaperResult Set(IEnumerable<string> files, string name)
        {
            try
            {
                // Whatever is on screen now and is not ours is the user's latest choice: always the one to keep.
                if (!IsOursActive) Backup();
                Directory.CreateDirectory(WallpaperDir);
                foreach (var f in files) if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(f)), WallpaperDir, StringComparison.OrdinalIgnoreCase)) File.Copy(f, Path.Combine(WallpaperDir, Path.GetFileName(f)), true);
                var style = _reg.GetValue(DesktopKey, "WallpaperStyle") as string;
                var tile = _reg.GetValue(DesktopKey, "TileWallpaper") as string;
                _reg.SetValue(DesktopKey, "WallpaperStyle", FillStyle, RegistryValueKind.String);
                _reg.SetValue(DesktopKey, "TileWallpaper", "0", RegistryValueKind.String);
                if (!_desktop.Set(Path.Combine(WallpaperDir, name)))
                {
                    if (style != null) _reg.SetValue(DesktopKey, "WallpaperStyle", style, RegistryValueKind.String);
                    if (tile != null) _reg.SetValue(DesktopKey, "TileWallpaper", tile, RegistryValueKind.String);
                    _log("wallpaper | SystemParametersInfo failed");
                    return WallpaperResult.Failed;
                }
                _log("wallpaper | applied " + name);
                return WallpaperResult.Applied;
            }
            catch (Exception e) { _log("wallpaper | failed | " + e.Message); return WallpaperResult.Failed; }
        }

        void Backup()
        {
            Directory.CreateDirectory(BackupDir);
            var lines = new List<string>();
            foreach (var n in new[] { "WallPaper", "WallpaperStyle", "TileWallpaper" })
                lines.Add(n + "=" + (_reg.GetValue(DesktopKey, n) as string ?? ""));
            // The original file can be deleted later; Windows keeps its own copy of the image in use.
            if (_transcoded != null && File.Exists(_transcoded)) SafeFile.Write(BackupImage, s =>
            {
                using (var image = new FileStream(_transcoded, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) image.CopyTo(s);
            });
            SafeFile.WriteLines(BackupFile, lines);
            _log("wallpaper | previous saved");
        }

        // Revert-all and uninstall: only undo OpTicX's own wallpaper, never one the user picked since, nor when they chose to keep theirs.
        public RestoreResult RestoreIfOurs()
        {
            if (KeepCustom || !IsOursActive) return HasBackup ? RestoreResult.Skipped : RestoreResult.NoBackup;
            return Restore();
        }

        public RestoreResult Restore()
        {
            if (!HasBackup) return RestoreResult.NoBackup;
            try
            {
                var v = File.ReadAllLines(BackupFile).Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
                v.TryGetValue("WallPaper", out var path);
                // A solid colour has no file ("" restores it); otherwise the original, or our copy if it is gone.
                // TranscodedWallpaper now holds the OpTicX image: the saved copy is the user's picture.
                var isTranscoded = _transcoded != null && !string.IsNullOrEmpty(path) && string.Equals(Path.GetFullPath(path ?? "x"), Path.GetFullPath(_transcoded), StringComparison.OrdinalIgnoreCase);
                var target = string.IsNullOrEmpty(path) ? ""
                    : !isTranscoded && File.Exists(path) ? path
                    : File.Exists(BackupImage) ? BackupImage : null;
                if (target == null) { _log("wallpaper | restore failed, no image"); return RestoreResult.Failed; }
                var before = new Dictionary<string, string>();
                foreach (var n in new[] { "WallpaperStyle", "TileWallpaper" })
                {
                    before[n] = _reg.GetValue(DesktopKey, n) as string;
                    if (v.TryGetValue(n, out var val) && val != "") _reg.SetValue(DesktopKey, n, val, RegistryValueKind.String);
                }
                if (!_desktop.Set(target))
                {
                    foreach (var kv in before) if (kv.Value != null) _reg.SetValue(DesktopKey, kv.Key, kv.Value, RegistryValueKind.String);
                    _log("wallpaper | restore failed, SystemParametersInfo");
                    return RestoreResult.Failed;
                }
                // Keep the copied image while it is the wallpaper in use; drop the record so the state reads "other wallpaper".
                File.Delete(BackupFile);
                if (target != BackupImage) try { File.Delete(BackupImage); } catch { }
                _log("wallpaper | restored");
                return RestoreResult.Restored;
            }
            catch (Exception e) { _log("wallpaper | restore failed | " + e.Message); return RestoreResult.Failed; }
        }
    }

    public class WindowsDesktopWallpaper : IDesktopWallpaper
    {
        const int SPI_SETDESKWALLPAPER = 0x14, SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2, ENUM_CURRENT_SETTINGS = -1;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SystemParametersInfo(int action, int param, string vparam, int winIni);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);

        public bool Set(string path) => SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

        public (int Width, int Height) PrimaryScreen()
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            return EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) ? (dm.dmPelsWidth, dm.dmPelsHeight) : (0, 0);
        }
    }
}
