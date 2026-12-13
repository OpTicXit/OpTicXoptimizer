using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpTicX.Engine.Power
{
    public class PowerRecommendation { public PowerSettingInfo Setting; public uint Value; public string Reason; } // "note" (same on every PC) | a PowerColumn name | "windows"
    public class PowerSkip { public PowerSettingInfo Setting; public string Reason; } // "laptop" | "invalid" | "unknown"

    public class PowerRecommendationPlan
    {
        public List<PowerRecommendation> Targets = new List<PowerRecommendation>(); // every value the option sets, changed or not
        public List<PowerRecommendation> Changes = new List<PowerRecommendation>();
        public List<PowerSkip> Skipped = new List<PowerSkip>();
        public int AlreadySet;
    }

    // What each option would write on this PC: only plugged-in values, and only values this PC accepts
    // (an option it lists or inside its range).
    public static class PowerRecommendations
    {
        public static PowerRecommendationPlan Build(IEnumerable<PowerSettingInfo> settings, PowerNotes notes, PowerColumn column)
        {
            var plan = new PowerRecommendationPlan();
            var gentle = column == PowerColumn.Laptop || column == PowerColumn.Hot;
            foreach (var s in settings ?? new PowerSettingInfo[0])
            {
                if (notes == null || !notes.TryGet(s.SettingGuid, out var n) || n.Apply == null) continue;
                uint value = n.Apply.Ac;
                var reason = "note";
                if (PowerLimits.TryGet(s.SettingGuid, column, out var computed))
                {
                    if (!(computed ?? s.AcWindows).HasValue) { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "unknown" }); continue; }
                    value = (computed ?? s.AcWindows).Value; reason = column.ToString();
                }
                else if (gentle && !string.IsNullOrEmpty(n.Apply.Laptop))
                {
                    if (n.Apply.Laptop == "skip") { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "laptop" }); continue; }
                    if (!uint.TryParse(n.Apply.Laptop, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); continue; }
                }
                if (!Accepts(s, value)) { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); continue; }
                Add(plan, s, value, reason);
            }
            return plan;
        }

        // "Recomendado de Windows": every setting back to the value Windows ships for its Balanced plan.
        public static PowerRecommendationPlan BuildWindows(IEnumerable<PowerSettingInfo> settings)
        {
            var plan = new PowerRecommendationPlan();
            foreach (var s in settings ?? new PowerSettingInfo[0])
                if (s.AcWindows.HasValue && Accepts(s, s.AcWindows.Value)) Add(plan, s, s.AcWindows.Value, "windows");
            return plan;
        }

        static void Add(PowerRecommendationPlan plan, PowerSettingInfo s, uint value, string reason)
        {
            var r = new PowerRecommendation { Setting = s, Value = value, Reason = reason };
            plan.Targets.Add(r);
            if (s.Ac == value) plan.AlreadySet++; else plan.Changes.Add(r);
        }

        static bool Accepts(PowerSettingInfo s, uint v) =>
            s.Options.Count > 0 ? s.Options.Any(o => o.Value == v)
            : s.Min.HasValue && s.Max.HasValue && v >= s.Min.Value && v <= s.Max.Value; // unknown range: don't guess
    }
}
