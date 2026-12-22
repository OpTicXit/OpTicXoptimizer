using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OpTicX.App.Controls
{
    /// <summary>Sidebar section: a coloured header that opens and closes the list of its pages. MainWindow keeps one open at a time.</summary>
    public class NavGroup : HeaderedContentControl
    {
        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(NavGroup),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((NavGroup)d).Toggled?.Invoke(d, System.EventArgs.Empty)));
        public static readonly DependencyProperty HasCurrentProperty = DependencyProperty.Register(nameof(HasCurrent), typeof(bool), typeof(NavGroup));
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(NavGroup));
        public static readonly DependencyProperty TintProperty = DependencyProperty.Register(nameof(Tint), typeof(Brush), typeof(NavGroup));

        public event System.EventHandler Toggled;
        public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
        /// <summary>The open page is one of this section's: a dot marks it while the section is closed.</summary>
        public bool HasCurrent { get => (bool)GetValue(HasCurrentProperty); set => SetValue(HasCurrentProperty, value); }
        public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
        public Brush Tint { get => (Brush)GetValue(TintProperty); set => SetValue(TintProperty, value); }

        public bool Holds(object page) => Content is Panel p && p.Children.OfType<Button>().Any(b => Equals(b.CommandParameter, page));
    }
}
