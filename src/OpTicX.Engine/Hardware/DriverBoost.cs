using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Engine;

namespace OpTicX.Engine.Hardware
{
    /// <summary>A graphics driver that is installed and still as it came: one step puts an OpTicX profile in it. One that already has a profile is left alone.</summary>
    public class DriverBoost
    {
        public static readonly string[] Modes = { "latency", "performance" };

        public string Vendor { get; private set; } // nvidia | amd
        public string Name { get; private set; }
        Func<string, IReadOnlyList<string>> apply;

        /// <summary>The settings the driver did not take. The way back is saved first; the vendor's page and «Revert all» use it.</summary>
        public IReadOnlyList<string> Apply(string mode) => apply(mode);

        public static IReadOnlyList<DriverBoost> Ready(CliContext ctx)
        {
            var l = new List<DriverBoost>();
            if (ctx.NvidiaProfile?.Available == true)
            {
                ctx.NvidiaProfile.Read();
                var card = NvidiaProfiles.Find(ctx.Gpus?.Invoke().FirstOrDefault(g => g.Vendor == "nvidia")?.Name, ctx.System?.IsLaptop ?? false);
                if (card != null && ctx.NvidiaProfile.CardId == null) l.Add(new DriverBoost { Vendor = "nvidia", Name = "NVIDIA " + card.Model, apply = m => ctx.NvidiaProfile.Apply(card, m) });
            }
            if (ctx.Radeon?.Available == true)
            {
                var name = ctx.Radeon.Read().Name;
                if (ctx.Radeon.Mode == null) l.Add(new DriverBoost { Vendor = "amd", Name = string.IsNullOrWhiteSpace(name) ? "AMD Radeon" : name, apply = ctx.Radeon.Apply });
            }
            return l;
        }
    }
}
