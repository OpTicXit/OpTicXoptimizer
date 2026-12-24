using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using OpTicX.Build;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // The committed brand bitmaps are what tools/OpTicX.Build --render-brand produces from assets/brand/*.xaml.
    // Sizes, transparency and the ICO directory are checked, not bytes: WPF rendering may differ by a pixel per machine.
    public class BrandAssetsTests
    {
        static string Dir()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "OpTicX.sln"))) return Path.Combine(d.FullName, "assets", "brand");
            throw new DirectoryNotFoundException("repo root");
        }

        static BitmapSource Open(string path) => BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];

        [Fact]
        public void Pngs_AllSizes_Transparent()
        {
            foreach (var s in BrandRender.PngSizes)
            {
                var b = Open(Path.Combine(Dir(), "png", "isotype-" + s + ".png"));
                Assert.Equal(s, b.PixelWidth);
                Assert.Equal(s, b.PixelHeight);
                var px = new byte[4];
                new FormatConvertedBitmap(b, System.Windows.Media.PixelFormats.Bgra32, null, 0).CopyPixels(new System.Windows.Int32Rect(0, 0, 1, 1), px, 4, 0);
                Assert.Equal(0, px[3]); // corner is outside the rhombus
            }
        }

        [Fact]
        public void PlaybookImages_SizesAndTransparentCorner()
        {
            var files = PlaybookGenerator.ButtonColors.Keys.Select(k => (k + ".png", BrandRender.ButtonSize)).Concat(new[] { (BrandRender.PlaybookImage, BrandRender.PlaybookSize) });
            foreach (var (file, size) in files)
            {
                var b = Open(Path.Combine(Dir(), "playbook", file));
                Assert.Equal(size, b.PixelWidth);
                Assert.Equal(size, b.PixelHeight);
                var px = new byte[4];
                new FormatConvertedBitmap(b, System.Windows.Media.PixelFormats.Bgra32, null, 0).CopyPixels(new System.Windows.Int32Rect(0, 0, 1, 1), px, 4, 0);
                Assert.Equal(0, px[3]);
            }
        }

        [Fact]
        public void Ico_HasEverySize()
        {
            var bytes = File.ReadAllBytes(Path.Combine(Dir(), "OpTicX.ico"));
            Assert.Equal(1, BitConverter.ToInt16(bytes, 2));
            var count = BitConverter.ToInt16(bytes, 4);
            var sizes = Enumerable.Range(0, count).Select(i => bytes[6 + 16 * i] == 0 ? 256 : bytes[6 + 16 * i]).ToArray();
            Assert.Equal(BrandRender.IcoSizes, sizes);
        }

        [Fact]
        public void Wallpapers_ThreeSizes()
        {
            foreach (var (w, h) in BrandRender.WallpaperSizes)
            {
                var b = Open(Path.Combine(Dir(), "wallpaper", BrandRender.WallpaperName(w, h)));
                Assert.Equal(w, b.PixelWidth);
                Assert.Equal(h, b.PixelHeight);
            }
        }

        [Fact]
        public void IcoWriter_Directory()
        {
            var ico = BrandRender.Ico(new[] { 16, 256 }, new[] { new byte[] { 1, 2 }, new byte[] { 3 } });
            Assert.Equal(2, BitConverter.ToInt16(ico, 4));
            Assert.Equal(16, ico[6]);
            Assert.Equal(0, ico[22]); // 256 is written as 0
            Assert.Equal(6 + 32, BitConverter.ToInt32(ico, 6 + 12));
            Assert.Equal(6 + 32 + 2, BitConverter.ToInt32(ico, 22 + 12));
        }
    }
}
