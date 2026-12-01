using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;

namespace OpTicX.App.ViewModels
{
    public class HomeViewModel : ObservableObject
    {
        // Mirrors Profile.* in the string files (view-models stay free of WPF resources).
        static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>
        {
            ["seguro"] = new[] { "Seguro", "Safe" }, ["competitivo"] = new[] { "Competitivo", "Competitive" },
            ["extremo"] = new[] { "Extremo", "Extreme" }, ["torneo"] = new[] { "Torneo", "Tournament" },
            ["hardcore"] = new[] { "Hardcore", "Hardcore" },
        };

        readonly IReadOnlyList<TweakRowViewModel> rows;
        readonly string profileFile;
        readonly Localizer loc;
        string profileId;
        int applied, notApplied, reverted;
        bool customized;

        public HomeViewModel(IEnumerable<TweakRowViewModel> rows, string profileFile, Localizer loc, Action goToProfiles)
        {
            this.rows = rows.ToList(); this.profileFile = profileFile; this.loc = loc;
            ChangeProfile = new RelayCommand(_ => goToProfiles());
            loc.LanguageChanged += (s, e) => Raise(nameof(ProfileLabel));
            Refresh();
        }

        public string ProfileId { get => profileId; private set { if (Set(ref profileId, value)) Raise(nameof(ProfileLabel)); } }
        public int AppliedCount { get => applied; private set => Set(ref applied, value); }
        public int NotAppliedCount { get => notApplied; private set => Set(ref notApplied, value); }
        public int RevertedByWindowsCount { get => reverted; private set => Set(ref reverted, value); }
        public ICommand ChangeProfile { get; }

        public string ProfileLabel
        {
            get
            {
                var es = loc.Language == "es";
                if (profileId == null) return es ? "Ninguno" : "None";
                var name = Names.TryGetValue(profileId, out var n) ? n[es ? 0 : 1] : profileId;
                return customized ? name + (es ? " (personalizado)" : " (customized)") : name;
            }
        }

        // Re-reads the profile file and the counters from the rows' current status.
        public void Refresh()
        {
            string id = null;
            try { if (File.Exists(profileFile)) id = File.ReadAllText(profileFile).Trim(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            customized = !string.IsNullOrEmpty(id) && ProfileMath.IsCustomized(rows, id);
            ProfileId = string.IsNullOrEmpty(id) ? null : id;
            Raise(nameof(ProfileLabel));
            AppliedCount = rows.Count(r => r.Status == RowStatus.Applied);
            NotAppliedCount = rows.Count(r => r.Status == RowStatus.NotApplied);
            RevertedByWindowsCount = rows.Count(r => r.Status == RowStatus.RevertedByWindows);
        }
    }
}
