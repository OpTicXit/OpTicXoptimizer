using System.Collections.Generic;
using System.Linq;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Profiles
{
    public static class ProfileMath
    {
        static bool IsCompatibleToggle(TweakRowViewModel r) => r.Tweak.Type == "toggle" && r.Status != RowStatus.NotCompatible;
        static bool InProfile(TweakRowViewModel r, string p) => r.Tweak.Profiles != null && r.Tweak.Profiles.Contains(p);

        public static IEnumerable<TweakRowViewModel> Members(IEnumerable<TweakRowViewModel> rows, string profile) =>
            rows.Where(r => IsCompatibleToggle(r) && InProfile(r, profile));

        // Opt-in members never make a profile "customized", applied or not.
        public static bool IsCustomized(IEnumerable<TweakRowViewModel> rows, string profile) =>
            rows.Where(IsCompatibleToggle).Any(r => InProfile(r, profile)
                ? !r.Tweak.OptIn && r.Status != RowStatus.Applied
                : r.Status == RowStatus.Applied || r.Status == RowStatus.Partial);
    }
}
