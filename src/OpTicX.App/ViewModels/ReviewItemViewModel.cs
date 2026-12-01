using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class ReviewItemViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly bool laptopWarn;
        bool isChecked;

        public ReviewItemViewModel(TweakRowViewModel row, bool isRevert, bool laptopWarn, Localizer loc)
        {
            Row = row; IsRevert = isRevert; this.laptopWarn = laptopWarn; this.loc = loc;
            isChecked = isRevert || !row.Tweak.OptIn;
            if (loc != null) loc.LanguageChanged += (s, e) => Raise(nameof(Warning));
        }

        public TweakRowViewModel Row { get; }
        public bool IsRevert { get; }
        public bool IsChecked { get => isChecked; set => Set(ref isChecked, value); }

        public string Warning
        {
            get
            {
                var laptop = loc != null && loc.Language == "es"
                    ? "Es un portátil: este ajuste puede aumentar el consumo y reducir la batería."
                    : "This is a laptop: this setting can raise power use and reduce battery life.";
                var t = Row.Tradeoff;
                return !laptopWarn ? t : string.IsNullOrEmpty(t) ? laptop : t + " " + laptop;
            }
        }

        public bool HasWarning => !string.IsNullOrEmpty(Warning);
    }
}
