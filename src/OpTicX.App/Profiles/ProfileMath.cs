using System.Collections.Generic;
using System.Linq;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Install;

namespace OpTicX.App.Profiles
{
    public class PreviewGroup
    {
        public string Category { get; set; }
        public IReadOnlyList<TweakRowViewModel> Rows { get; set; }
    }

    public class ProfilePreview
    {
        static IReadOnlyList<PreviewGroup> Group(IEnumerable<TweakRowViewModel> rows) =>
            rows.GroupBy(r => r.Category).Select(g => new PreviewGroup { Category = g.Key, Rows = g.ToList() }).ToList();
        public IReadOnlyList<PreviewGroup> ApplyGroups => Group(ToApply);
        public IReadOnlyList<PreviewGroup> RevertGroups => Group(ToRevert);
        public bool IsEmpty => ToApply.Count == 0 && ToRevert.Count == 0;
        public IReadOnlyList<TweakRowViewModel> ToApply { get; set; }
        public IReadOnlyList<TweakRowViewModel> ToRevert { get; set; }
        // Applied outside the profile but with no saved original: shown, never reverted.
        public IReadOnlyList<TweakRowViewModel> NotRevertable { get; set; }
    }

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
                : !r.Gone && (r.Status == RowStatus.Applied || r.Status == RowStatus.Partial));

        // The one selection both the review and the preview use, so they cannot drift.
        public static ProfilePreview Plan(IEnumerable<TweakRowViewModel> rows, CliContext ctx, string profile)
        {
            var all = rows.ToList();
            var members = new HashSet<TweakRowViewModel>(Members(all, profile));
            // Only what OpTicX saved an original for is reverted; an unreadable tweak is left out.
            bool Saved(TweakRowViewModel r) { try { return ctx.Engine.HasOriginals(r.Tweak); } catch { return false; } }
            bool AppliedNonMember(TweakRowViewModel r) => r.Tweak.Type == "toggle" && !r.Gone && !members.Contains(r) && (r.Status == RowStatus.Applied || r.Status == RowStatus.Partial);
            return new ProfilePreview
            {
                ToApply = members.Where(r => r.Status != RowStatus.Applied).ToList(),
                ToRevert = all.Where(r => AppliedNonMember(r) && Saved(r)).ToList(),
                NotRevertable = all.Where(r => AppliedNonMember(r) && !Saved(r)).ToList(),
            };
        }
    }
}
