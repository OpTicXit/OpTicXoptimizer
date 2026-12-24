using System.Windows;
using System.Windows.Media;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    /// <summary>One palette in Settings: its name, a sample of its colours, and whether it is the one in use.</summary>
    public sealed class PaletteChoice : ObservableObject
    {
        readonly SettingsViewModel settings;
        internal PaletteChoice(SettingsViewModel s, string id) { settings = s; Id = id; }

        public string Id { get; }
        public string Name => settings.Localizer.Text("Palette." + Id);
        public bool IsSelected { get => settings.CurrentPalette == Id; set { if (value) settings.PickPalette(Id); } }

        /// <summary>The four colours side by side; the one that leads takes the most room.</summary>
        public Brush Sample
        {
            get
            {
                var c = Palettes.Sample(Palettes.Look(settings.Options.Theme), Id);
                var at = new[] { 0, 0.46, 0.66, 0.84, 1 };
                var stops = new GradientStopCollection();
                for (var i = 0; i < 4; i++) { stops.Add(new GradientStop(c[i], at[i])); stops.Add(new GradientStop(c[i], at[i + 1])); }
                var b = new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 0)); b.Freeze();
                return b;
            }
        }

        internal void Refresh() { Raise(nameof(Name)); Raise(nameof(IsSelected)); Raise(nameof(Sample)); }
    }
}
