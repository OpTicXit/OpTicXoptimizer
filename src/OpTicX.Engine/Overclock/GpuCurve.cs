using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Overclock
{
    /// <summary>What to change on a graphics card by hand. Only what is not null is written.</summary>
    public class GpuSettings
    {
        public const int AutoFan = -1;
        public Dictionary<string, int> Values = new Dictionary<string, int>();
        /// <summary>One offset (kHz) per point of the voltage/frequency curve. Empty = take the curve off.</summary>
        public int[] Curve;
        /// <summary>Fixed speed in %, or AutoFan.</summary>
        public int? Fan;
        public bool IsEmpty => Values.Count == 0 && Curve == null && Fan == null;
    }

    /// <summary>Edits of the voltage/frequency curve. A curve never goes down: a point that is moved takes its neighbours along when they would cross it.</summary>
    public static class GpuCurve
    {
        public static int[] Factory(IReadOnlyList<VfPoint> p) => p.Select(x => x.Khz - x.OffsetKhz).ToArray();
        public static int[] Now(IReadOnlyList<VfPoint> p) => p.Select(x => x.Khz).ToArray();

        /// <summary>Offsets inside what the card allows for the core clock. Not rounded: after flattening, a later point even 1 MHz higher would make the card go up to its voltage.</summary>
        public static int[] Offsets(int[] factory, int[] target, int min, int max) =>
            factory.Select((f, i) => Math.Max(min, Math.Min(max, target[i] - f))).ToArray();

        public static int[] Move(int[] target, int i, int khz) =>
            target.Select((t, j) => j == i ? khz : j < i ? Math.Min(t, khz) : Math.Max(t, khz)).ToArray();

        /// <summary>From this point on the card stays at this clock, so it never asks for more voltage: how a card is undervolted.</summary>
        public static int[] Flatten(int[] target, int i) => target.Select((t, j) => j < i ? Math.Min(t, target[i]) : target[i]).ToArray();

        public static int[] Shift(int[] target, int khz) => target.Select(t => t + khz).ToArray();

        /// <summary>Afterburner may round to the card's own steps (about 15 MHz).</summary>
        public static bool Same(IReadOnlyList<int> asked, IReadOnlyList<int> got, int tolerance = 16000) =>
            asked.Count == got.Count && !asked.Where((a, i) => Math.Abs(a - got[i]) > tolerance).Any();
    }
}
