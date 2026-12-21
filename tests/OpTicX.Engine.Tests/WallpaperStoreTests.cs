using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Wallpaper;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class FakeDesktopWallpaper : IDesktopWallpaper
    {
        readonly FakeRegistry _reg;
        public bool Works = true;
        public (int, int) Screen = (1920, 1080);
        public readonly List<string> Calls = new List<string>();
        public FakeDesktopWallpaper(FakeRegistry reg) { _reg = reg; }
        public bool Set(string path)
        {
            Calls.Add(path);
            if (!Works) return false;
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", path, Microsoft.Win32.RegistryValueKind.String); // as SPIF_UPDATEINIFILE does
            return true;
        }
        public (int Width, int Height) PrimaryScreen() => Screen;
    }

    public class WallpaperStoreTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-wall-" + Guid.NewGuid().ToString("N"));
        readonly FakeRegistry _reg = new FakeRegistry();
        readonly FakeDesktopWallpaper _desk;
        readonly List<string> _log = new List<string>();

        public WallpaperStoreTests()
        {
            _desk = new FakeDesktopWallpaper(_reg);
            Directory.CreateDirectory(Source);
            foreach (var s in WallpaperStore.Sizes) File.WriteAllText(Path.Combine(Source, WallpaperStore.FileName(s.W, s.H)), s.W + "");
            Directory.CreateDirectory(Path.GetDirectoryName(Transcoded));
            File.WriteAllText(Transcoded, "previous image");
            File.WriteAllText(Previous, "mine");
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", Previous, Microsoft.Win32.RegistryValueKind.String);
            _reg.SetValue(WallpaperStore.DesktopKey, "WallpaperStyle", "2", Microsoft.Win32.RegistryValueKind.String);
            _reg.SetValue(WallpaperStore.DesktopKey, "TileWallpaper", "0", Microsoft.Win32.RegistryValueKind.String);
        }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        string Source => Path.Combine(_dir, "app", "wallpaper");
        string User => Path.Combine(_dir, "user");
        string Transcoded => Path.Combine(_dir, "themes", "TranscodedWallpaper");
        string Previous => Path.Combine(_dir, "my.jpg");
        object Reg(string n) => _reg.GetValue(WallpaperStore.DesktopKey, n);
        WallpaperStore Store() => new WallpaperStore(_reg, _desk, User, Transcoded, _log.Add);

        [Fact] public void ApplyPicture_IsUndoneLikeOurs()
        {
            var pic = Path.Combine(_dir, "forest.jpg"); File.WriteAllText(pic, "f"); var s = Store();
            Assert.Equal(WallpaperResult.Missing, s.ApplyPicture(pic + "x")); Assert.Equal(Previous, Reg("WallPaper"));
            Assert.Equal(WallpaperResult.Applied, s.ApplyPicture(pic));
            Assert.Equal(Path.Combine(s.WallpaperDir, "forest.jpg"), Reg("WallPaper")); Assert.True(s.IsOursActive);
            Assert.Equal(RestoreResult.Restored, s.RestoreIfOurs()); Assert.Equal(Previous, Reg("WallPaper"));
            s.KeepCustom = true; Assert.Equal(WallpaperResult.Kept, s.ApplyPicture(pic));
        }

        [Fact] public void Apply_BacksUpThenSetsFill()
        {
            var s = Store();
            Assert.Equal(WallpaperResult.Applied, s.Apply(Source));
            Assert.True(s.HasBackup);
            Assert.True(s.IsOursActive);
            Assert.Equal(Path.Combine(s.WallpaperDir, "OpTicX-wallpaper-1920x1080.jpg"), Reg("WallPaper"));
            Assert.Equal("10", Reg("WallpaperStyle"));
            Assert.True(File.Exists(Path.Combine(User, "wallpaper-backup", "previous-wallpaper.jpg")));
        }

        [Theory, InlineData(1366, 768, 1920), InlineData(1920, 1200, 2560), InlineData(2560, 1440, 2560), InlineData(5120, 2880, 3840), InlineData(0, 0, 3840)]
        public void Pick_CoversScreen(int w, int h, int expected) => Assert.Equal(expected, WallpaperStore.Pick((w, h)).W);

        [Fact] public void ApplyTwice_KeepsTheUsersBackup()
        {
            var s = Store();
            s.Apply(Source);
            s.Apply(Source);
            Assert.Equal(RestoreResult.Restored, s.Restore());
            Assert.Equal(Previous, Reg("WallPaper"));
            Assert.Equal("2", Reg("WallpaperStyle"));
        }

        [Fact] public void Restore_OriginalGone_UsesCopy()
        {
            var s = Store();
            s.Apply(Source);
            File.Delete(Previous);
            Assert.Equal(RestoreResult.Restored, s.Restore());
            Assert.Equal(Path.Combine(User, "wallpaper-backup", "previous-wallpaper.jpg"), Reg("WallPaper"));
            Assert.False(s.HasBackup);
        }

        [Fact] public void PreviousWasTranscoded_RestoresSavedCopy_NotOurImage()
        {
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", Transcoded, Microsoft.Win32.RegistryValueKind.String);
            var s = Store();
            s.Apply(Source);
            File.WriteAllText(Transcoded, "now the OpTicX image"); // what Windows does after SPI
            Assert.Equal(RestoreResult.Restored, s.Restore());
            var copy = Path.Combine(User, "wallpaper-backup", "previous-wallpaper.jpg");
            Assert.Equal(copy, Reg("WallPaper"));
            Assert.Equal("previous image", File.ReadAllText(copy));
        }

        [Fact] public void UserPickedNewWallpaper_NextApplyRefreshesBackup()
        {
            var s = Store();
            s.Apply(Source);
            var newer = Path.Combine(_dir, "newer.jpg"); File.WriteAllText(newer, "n");
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", newer, Microsoft.Win32.RegistryValueKind.String);
            s.Apply(Source);
            s.Restore();
            Assert.Equal(newer, Reg("WallPaper"));
        }

        [Fact] public void RestoreIfOurs_LeavesUsersOwnChoice()
        {
            var s = Store();
            s.Apply(Source);
            var newer = Path.Combine(_dir, "newer.jpg"); File.WriteAllText(newer, "n");
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", newer, Microsoft.Win32.RegistryValueKind.String);
            Assert.Equal(RestoreResult.Skipped, s.RestoreIfOurs());
            Assert.Equal(newer, Reg("WallPaper"));
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", Path.Combine(s.WallpaperDir, "OpTicX-wallpaper-1920x1080.jpg"), Microsoft.Win32.RegistryValueKind.String);
            s.KeepCustom = true;
            Assert.Equal(RestoreResult.Skipped, s.RestoreIfOurs());
        }

        [Fact] public void Restore_NoBackup() => Assert.Equal(RestoreResult.NoBackup, Store().Restore());

        [Fact] public void Keep_DoesNothing_UnlessForced()
        {
            var s = Store();
            s.KeepCustom = true;
            Assert.True(Store().KeepCustom); // persisted in settings.txt
            Assert.Equal(WallpaperResult.Kept, s.Apply(Source));
            Assert.Empty(_desk.Calls);
            Assert.Equal(Previous, Reg("WallPaper"));
            Assert.Equal(WallpaperResult.Applied, s.Apply(Source, force: true));
        }

        [Fact] public void MissingFile_ChangesNothing()
        {
            File.Delete(Path.Combine(Source, "OpTicX-wallpaper-2560x1440.jpg"));
            var s = Store();
            Assert.Equal(WallpaperResult.Missing, s.Apply(Source));
            Assert.Empty(_desk.Calls);
            Assert.Equal("2", Reg("WallpaperStyle"));
            Assert.Contains(_log, l => l.StartsWith("wallpaper | missing"));
        }

        [Fact] public void SystemCallFails_Reported_StyleRestored()
        {
            _desk.Works = false;
            var s = Store();
            Assert.Equal(WallpaperResult.Failed, s.Apply(Source));
            Assert.Equal(Previous, Reg("WallPaper"));
            Assert.Equal("2", Reg("WallpaperStyle"));
            Assert.Contains(_log, l => l.Contains("SystemParametersInfo"));
        }

        [Fact] public void SolidColour_RestoresEmpty()
        {
            _reg.SetValue(WallpaperStore.DesktopKey, "WallPaper", "", Microsoft.Win32.RegistryValueKind.String);
            var s = Store();
            s.Apply(Source);
            Assert.Equal(RestoreResult.Restored, s.Restore());
            Assert.Equal("", Reg("WallPaper"));
        }
    }
}
