using System.Globalization;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.App.ViewModels
{
    // One Afterburner control of the selected GPU: current, factory and maximum value, or "not available".
    public class GpuControlRowViewModel
    {
        // The page never lists a plain clock next to its boost control, so there is no shadowed case here.
        public GpuControlRowViewModel(string id, GpuControl c, Localizer loc, int? limit = null)
        {
            Id = id;
            Name = loc.Text("Overclock.Control." + id);
            IsAvailable = c != null && c.Available;
            if (!IsAvailable) { UnavailableText = loc.Text("Overclock.Unavailable"); return; }
            Value = Format(id, c.Value); Factory = Format(id, c.Default); Max = Format(id, c.Max);
            Limit = limit.HasValue ? Format(id, limit.Value) : "";
        }

        public string Id { get; }
        public string Name { get; }
        public bool IsAvailable { get; }
        public string UnavailableText { get; } = "";
        public string Value { get; } = "";
        public string Factory { get; } = "";
        public string Max { get; } = "";
        public string Limit { get; } = "";

        // Clock values are kHz (boost ones are offsets over the factory clock).
        public static string Format(string id, int v)
        {
            switch (id)
            {
                case "CoreBoost":
                case "MemoryBoost": return (v > 0 ? "+" : "") + Mhz(v);
                case "CoreClock":
                case "MemoryClock": return Mhz(v);
                case "PowerLimit": return v.ToString(CultureInfo.InvariantCulture) + " %";
                default: return v.ToString(CultureInfo.InvariantCulture) + " °C";
            }
        }

        static string Mhz(int kHz) => (kHz / 1000.0).ToString("0.##", CultureInfo.InvariantCulture) + " MHz";
    }
}
