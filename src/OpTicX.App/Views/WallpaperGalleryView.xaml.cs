using System.Windows;
using System.Windows.Controls;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public partial class WallpaperGalleryView : UserControl
    {
        public WallpaperGalleryView() { InitializeComponent(); }

        // Only shows it: applying is the job of the page's own button, as with the others.
        void OnOwn(object sender, RoutedEventArgs e)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "JPG, PNG, BMP|*.jpg;*.jpeg;*.png;*.bmp" };
            if (d.ShowDialog(Window.GetWindow(this)) == true) (DataContext as WallpaperGallery)?.AddOwn(d.FileName);
        }
    }
}
