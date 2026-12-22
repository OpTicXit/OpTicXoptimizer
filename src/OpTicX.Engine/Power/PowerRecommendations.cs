using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpTicX.Engine.Power
{
    public class PowerRecommendation { public PowerSettingInfo Setting; public uint Value; public string Reason; public bool Battery; } // "note" (same on every PC) | "laptop" | "windows" | a plan of PowerPlans | "hot"
    public class PowerSkip { public PowerSettingInfo Setting; public string Reason; } // "laptop" | "invalid" | "hot"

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
        public static PowerRecommendationPlan Build(IEnumerable<PowerSettingInfo> settings, PowerNotes notes, bool laptop)
        {
            var plan = new PowerRecommendationPlan();
            foreach (var s in settings ?? new PowerSettingInfo[0])
            {
                if (notes == null || !notes.TryGet(s.SettingGuid, out var n) || n.Apply == null) continue;
                uint value = n.Apply.Ac;
                var reason = "note";
                if (laptop && !string.IsNullOrEmpty(n.Apply.Laptop))
                {
                    if (n.Apply.Laptop == "skip") { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "laptop" }); continue; }
                    if (!uint.TryParse(n.Apply.Laptop, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); continue; }
                    reason = "laptop";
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

        internal static void Add(PowerRecommendationPlan plan, PowerSettingInfo s, uint value, string reason, bool battery = false)
        {
            var r = new PowerRecommendation { Setting = s, Value = value, Reason = reason, Battery = battery };
            plan.Targets.Add(r);
            if ((battery ? s.Dc : s.Ac) == value) plan.AlreadySet++; else plan.Changes.Add(r);
        }

        /// <summary>This PC lists the value, or it is inside its range.</summary>
        public static bool Accepts(PowerSettingInfo s, uint v) =>
            s.Options.Count > 0 ? s.Options.Any(o => o.Value == v)
            : s.Min.HasValue && s.Max.HasValue && v >= s.Min.Value && v <= s.Max.Value; // unknown range: don't guess
    }
}
