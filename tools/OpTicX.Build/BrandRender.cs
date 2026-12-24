using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace OpTicX.Build
{
    // Renders every brand bitmap from assets/brand/Brand.xaml and Wallpaper.xaml (the vector originals).
    public static class BrandRender
    {
        public static readonly int[] PngSizes = { 16, 24, 32, 48, 64, 128, 256, 512 };
        public static readonly int[] IcoSizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        public static readonly (int W, int H)[] WallpaperSizes = { (3840, 2160), (2560, 1440), (1920, 1080) };
        public const int FlatMax = 24; // the flat isotype (no bevels) is used at this size and below

        public static string WallpaperName(int w, int h) => "OpTicX-wallpaper-" + w + "x" + h + ".jpg";

        public static int Run(string root)
        {
            Exception error = null;
            var t = new Thread(() => { try { RenderAll(root); } catch (Exception e) { error = e; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) { Console.Error.WriteLine("render-brand: " + error); return 1; }
            return 0;
        }

        static ResourceDictionary Load(string path)
        {
            using (var s = File.OpenRead(path)) return (ResourceDictionary)XamlReader.Load(s);
        }

        public static void RenderAll(string root)
        {
            var dir = Path.Combine(root, "assets", "brand");
            var brand = Load(Path.Combine(dir, "Brand.xaml"));
            var wall = Load(Path.Combine(dir, "Wallpaper.xaml"));
            var png = Path.Combine(dir, "png");
            Directory.CreateDirectory(png);

            Drawing Iso(int size) => (Drawing)brand[size <= FlatMax ? "Brand.IsotypeFlatDrawing" : "Brand.IsotypeDrawing"];
            var icoFrames = new List<byte[]>();
            foreach (var s in PngSizes) SavePng(Render(Iso(s), s, s), Path.Combine(png, "isotype-" + s + ".png"));
            foreach (var s in IcoSizes) icoFrames.Add(EncodePng(Render(Iso(s), s, s)));
            File.WriteAllBytes(Path.Combine(dir, "OpTicX.ico"), Ico(IcoSizes, icoFrames));
            SavePng(Render((Drawing)brand["Brand.IsotypeWhiteDrawing"], 512, 512), Path.Combine(png, "isotype-white-512.png"));
            SavePng(Render((Drawing)brand["Brand.IsotypeBlackDrawing"], 512, 512), Path.Combine(png, "isotype-black-512.png"));
            SavePng(Render((Drawing)brand["Brand.LogoDarkDrawing"], 1200, 260), Path.Combine(png, "logo-dark.png"));
            SavePng(Render((Drawing)brand["Brand.LogoLightDrawing"], 1200, 260), Path.Combine(png, "logo-light.png"));
            SavePng(Splash((Drawing)brand["Brand.LogoDarkDrawing"]), Path.Combine(dir, "splash.png"));

            RenderPlaybook(dir, brand);

            var wdir = Path.Combine(dir, "wallpaper");
            Directory.CreateDirectory(wdir);
            foreach (var (w, h) in WallpaperSizes)
            {
                var enc = new JpegBitmapEncoder { QualityLevel = 95 };
                enc.Frames.Add(BitmapFrame.Create(Wallpaper((Drawing)wall["Brand.Wallpaper"], (Drawing)wall["Brand.WallpaperGlow"], w, h)));
                using (var f = File.Create(Path.Combine(wdir, WallpaperName(w, h)))) enc.Save(f);
            }
        }

        // The drawing's bounds (each one has a transparent frame) are scaled to w x h.
        public static BitmapSource Render(Drawing d, int w, int h)
        {
            var b = d.Bounds;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(w / b.Width, h / b.Height));
                dc.PushTransform(new TranslateTransform(-b.X, -b.Y));
                dc.DrawDrawing(d);
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            rtb.Freeze();
            return rtb;
        }

        public const string PlaybookImage = "playbook.png";
        public const int PlaybookSize = 256, ButtonSize = 128; // AME recommends 128 px high drawings for its buttons

        // What AME Wizard shows of the playbook: its picture, and one white drawing per profile button (Playbook.xaml).
        static void RenderPlaybook(string dir, ResourceDictionary brand)
        {
            var art = Load(Path.Combine(dir, "Playbook.xaml"));
            var pdir = Path.Combine(dir, "playbook");
            Directory.CreateDirectory(pdir);
            SavePng(PlaybookTile((Drawing)brand["Brand.IsotypeDrawing"]), Path.Combine(pdir, PlaybookImage));
            foreach (var key in PlaybookGenerator.ButtonColors.Keys)
                SavePng(Render((Drawing)art[key], ButtonSize, ButtonSize), Path.Combine(pdir, key + ".png"));
        }

        static BitmapSource PlaybookTile(Drawing iso)
        {
            const double S = PlaybookSize, Pad = 46;
            var frame = new RectangleGeometry(new Rect(3, 3, S - 6, S - 6), 54, 54);
            Brush Glow(Color c, double x, double y) => new RadialGradientBrush(Color.FromArgb(0x8C, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)) { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = 0.75, RadiusY = 0.75 };
            Color cyan = Color.FromRgb(0x08, 0xC9, 0xF5), violet = Color.FromRgb(0x76, 0x55, 0xF7);
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0x12, 0x1D, 0x40), Color.FromRgb(0x08, 0x0D, 0x1B), 90), null, frame);
                dc.DrawGeometry(Glow(cyan, 0.15, 0), null, frame);
                dc.DrawGeometry(Glow(violet, 0.9, 1), null, frame);
                dc.DrawGeometry(null, new Pen(new LinearGradientBrush(cyan, violet, 45), 3), frame);
                dc.PushTransform(new TranslateTransform(Pad, Pad));
                dc.PushTransform(new ScaleTransform((S - 2 * Pad) / iso.Bounds.Width, (S - 2 * Pad) / iso.Bounds.Height));
                dc.PushTransform(new TranslateTransform(-iso.Bounds.X, -iso.Bounds.Y));
                dc.DrawDrawing(iso);
            }
            var rtb = new RenderTargetBitmap(PlaybookSize, PlaybookSize, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            return rtb;
        }

        static BitmapSource Splash(Drawing logo)
        {
            const int W = 560, H = 220;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x0D, 0x16, 0x30)), new Pen(new SolidColorBrush(Color.FromArgb(0x55, 0x16, 0x8B, 0xFF)), 1), new Rect(0.5, 0.5, W - 1, H - 1), 18, 18);
                dc.PushTransform(new TranslateTransform(80, 80));
                dc.PushTransform(new ScaleTransform(400 / logo.Bounds.Width, 400 / logo.Bounds.Width));
                dc.DrawDrawing(logo);
            }
            var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            return rtb;
        }

        static BitmapSource Wallpaper(Drawing baseDrawing, Drawing glow, int w, int h)
        {
            var scale = w / 1920.0;
            var grid = new Grid { Width = w, Height = h };
            grid.Children.Add(new Image { Source = new DrawingImage(baseDrawing), Stretch = Stretch.Fill });
            grid.Children.Add(new Image { Source = new DrawingImage(glow), Stretch = Stretch.Fill, Opacity = 0.22, Effect = new BlurEffect { Radius = 140 * scale, KernelType = KernelType.Gaussian } });
            grid.Measure(new Size(w, h));
            grid.Arrange(new Rect(0, 0, w, h));
            grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            // JPEG has no alpha: flatten onto the base colour.
            return new FormatConvertedBitmap(rtb, PixelFormats.Bgr24, null, 0);
        }

        static byte[] EncodePng(BitmapSource b)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(b));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        static void SavePng(BitmapSource b, string path) => File.WriteAllBytes(path, EncodePng(b));

        // ICO with PNG-compressed entries (Windows Vista and later).
        public static byte[] Ico(IReadOnlyList<int> sizes, IReadOnlyList<byte[]> pngs)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Count);
                var offset = 6 + 16 * sizes.Count;
                for (var i = 0; i < sizes.Count; i++)
                {
                    var s = sizes[i] >= 256 ? 0 : sizes[i];
                    w.Write((byte)s); w.Write((byte)s); w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
                return ms.ToArray();
            }
        }
    }
}
