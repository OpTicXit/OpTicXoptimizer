using System;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Wallpaper;

namespace OpTicX.App.ViewModels
{
    // One picture of the wallpaper gallery.
    public class WallpaperItem : ObservableObject
    {
        public const string Ours = "opticx", Windows = "windows", Own = "own";
        static Task queue = Task.CompletedTask; // one picture at a time: they are large and the PC may be slow

        readonly int width;
        ImageSource image;
        bool asked;

        public WallpaperItem(string id, string path, string group, int width) { Id = id; Path = path; Group = group; this.width = width; }
        public string Id { get; }
        public string Path { get; }
        public string Group { get; }
        public string Name { get; private set; }
        public override string ToString() => Name; // what a screen reader says for the list item

        /// <summary>Small copy, read in the background the first time it is asked for.</summary>
        public ImageSource Image
        {
            get
            {
                if (!asked) { asked = true; queue = queue.ContinueWith(_ => Load(), TaskScheduler.Default); }
                return image;
            }
        }

        void Load()
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new Uri(Path); b.EndInit(); b.Freeze();
                image = b;
            }
            catch (Exception) { return; } // a damaged picture leaves an empty tile
            Raise(nameof(Image));
        }

        public void Say(Func<string, string> text) { Name = Id == Own ? System.IO.Path.GetFileName(Path) : text("Wall.Pic." + Id); Raise(nameof(Name)); }

        public WallpaperResult Apply(WallpaperStore store, string sourceDir) => Id == Ours ? store.Apply(sourceDir) : store.ApplyPicture(Path);
    }
}
