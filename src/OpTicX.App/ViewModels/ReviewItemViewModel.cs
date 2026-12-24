using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class ReviewItemViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly bool laptopWarn;
        readonly bool keepsPlan;
        bool isChecked;

        public ReviewItemViewModel(TweakRowViewModel row, bool isRevert, bool laptopWarn, Localizer loc, bool keepsPlan = false)
        {
            Row = row; IsRevert = isRevert; this.laptopWarn = laptopWarn; this.loc = loc; this.keepsPlan = keepsPlan;
            isChecked = isRevert || !row.Tweak.OptIn && !keepsPlan;
            if (loc != null) loc.LanguageChanged += (s, e) => Raise(nameof(Warning));
        }

        public TweakRowViewModel Row { get; }
        public bool IsRevert { get; }
        /// <summary>Left out because it would switch the user's own power plan.</summary>
        public bool KeepsPlan => keepsPlan;
        public bool IsChecked { get => isChecked; set => Set(ref isChecked, value); }

        public string Warning
        {
            get
            {
                if (keepsPlan) return loc?.Text("Rev.KeepsPlan") ?? "You use «OpTicX Equilibrio», so this is not ticked.";
                const string en = "This is a laptop: this setting can raise power use and reduce battery life.";
                var laptop = loc?.Text("Rev.Laptop", "Es un portátil: este ajuste puede aumentar el consumo y reducir la batería.", en) ?? en;
                var t = Row.Tradeoff;
                return !laptopWarn ? t : string.IsNullOrEmpty(t) ? laptop : t + " " + laptop;
            }
        }

        public bool HasWarning => !string.IsNullOrEmpty(Warning);
    }
}
