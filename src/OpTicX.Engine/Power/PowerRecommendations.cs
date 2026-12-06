using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpTicX.Engine.Power
{
    public class PowerRecommendation { public PowerSettingInfo Setting; public uint Value; }
    public class PowerSkip { public PowerSettingInfo Setting; public string Reason; } // "laptop" | "invalid"

    public class PowerRecommendationPlan
    {
        public List<PowerRecommendation> Changes = new List<PowerRecommendation>();
        public List<PowerSkip> Skipped = new List<PowerSkip>();
        public int AlreadySet;
    }

    // What "Aplicar valores recomendados" would write on this PC: only plugged-in values, only settings with an
    // OpTicX value, adapted to laptops, and only values this PC accepts (an option it lists or inside its range).
    public static class PowerRecommendations
    {
        public static PowerRecommendationPlan Build(IEnumerable<PowerSettingInfo> settings, PowerNotes notes, bool isLaptop)
        {
            var plan = new PowerRecommendationPlan();
            foreach (var s in settings ?? new PowerSettingInfo[0])
            {
                if (notes == null || !notes.TryGet(s.SettingGuid, out var n) || n.Apply == null) continue;
                uint value = n.Apply.Ac;
                if (isLaptop && !string.IsNullOrEmpty(n.Apply.Laptop))
                {
                    if (n.Apply.Laptop == "skip") { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "laptop" }); continue; }
                    if (!uint.TryParse(n.Apply.Laptop, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); continue; }
                }
                if (!Accepts(s, value)) { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); continue; }
                if (s.Ac == value) plan.AlreadySet++;
                else plan.Changes.Add(new PowerRecommendation { Setting = s, Value = value });
            }
            return plan;
        }

        static bool Accepts(PowerSettingInfo s, uint v) =>
            s.Options.Count > 0 ? s.Options.Any(o => o.Value == v)
            : s.Min.HasValue && s.Max.HasValue && v >= s.Min.Value && v <= s.Max.Value; // unknown range: don't guess
    }
}
