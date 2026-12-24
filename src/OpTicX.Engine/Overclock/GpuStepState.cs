using System;
using System.Collections.Generic;

namespace OpTicX.Engine.Overclock
{
    public enum StepKind { Limits, CoreClock, MemoryClock }
    public enum StepStatus { Testing, Stable, Failed, Interrupted }

    // Public properties: YamlDotNet serializes these.
    public class GpuStep
    {
        public StepKind Kind { get; set; }
        public Dictionary<string, int> Values { get; set; } = new Dictionary<string, int>();
        // Cur of the same keys just before this step; a revert goes back to these, never higher.
        public Dictionary<string, int> Previous { get; set; } = new Dictionary<string, int>();
        public StepStatus Status { get; set; }
        public DateTime AppliedUtc { get; set; }
    }

    public class GpuStepState
    {
        public string GpuId { get; set; }
        public Dictionary<string, int> Originals { get; set; } = new Dictionary<string, int>();
        /// <summary>The curve's offsets and the fan before the first change (null = the card has none; fan -1 = automatic). An empty curve = none in use.</summary>
        public List<int> OriginalCurve { get; set; }
        /// <summary>The MHz of each point with no offsets, from the last time the card was read like that.</summary>
        public List<int> FactoryCurve { get; set; }
        /// <summary>Voltage (µV) being tried by the automatic undervolt, only while it is; and the highest one that hung the PC: never tried again.</summary>
        public int? UndervoltTrying { get; set; }
        public int UndervoltFloor { get; set; }
        public int? OriginalFan { get; set; }
        public List<GpuStep> Steps { get; set; } = new List<GpuStep>();
        public bool CoreDone { get; set; }
        public bool MemoryDone { get; set; }
        public bool PastLimit { get; set; } // the user chose to go past the OpTicXit limit
    }

    public class GpuCheckpoint { public Dictionary<string, int> Values; public int Steps; public bool CoreDone, MemoryDone; }

    public class StepProposal
    {
        public StepKind Kind;
        public Dictionary<string, int> Values = new Dictionary<string, int>();
    }
}
