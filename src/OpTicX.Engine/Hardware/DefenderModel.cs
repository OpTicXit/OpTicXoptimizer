using System;
using System.Collections.Generic;
using System.Linq;

namespace OpTicX.Engine.Hardware
{
    // What the "Defender" page shows. Every piece comes from Windows' own interfaces (MSFT_MpComputerStatus,
    // SecurityCenter2, MSFT_MpPreference), never guessed. Null means "not read / unknown", shown as such.
    public class OtherAntivirus
    {
        public string Name { get; set; }
        public bool Enabled { get; set; }   // real-time protection on, as the Security Center reports it
        public bool UpToDate { get; set; }
    }

    // Raw read of Microsoft Defender's live state. Booleans are nullable: null = Windows did not report it.
    public class DefenderReadings
    {
        // false when the Defender WMI namespace is missing (e.g. after "turn off completely" disabled its services).
        public bool WmiAvailable { get; set; }
        public bool? AntivirusEnabled { get; set; }
        public bool? RealTimeProtectionEnabled { get; set; }
        public bool? AntispywareEnabled { get; set; }
        public bool? BehaviorMonitorEnabled { get; set; }
        public bool? IsTamperProtected { get; set; }
        // "Normal", "Passive", "SxS Passive Mode", "EDR Block Mode" (as Windows names it); null = unknown.
        public string RunningMode { get; set; }
        // Non-Defender antivirus products the Security Center knows about.
        public IReadOnlyList<OtherAntivirus> Others { get; set; } = new OtherAntivirus[0];
    }

    // The scan-related preferences OpTicX can tune and put back (all documented Set-MpPreference values).
    public class DefenderPrefs
    {
        public int? ScanAvgCpuLoadFactor { get; set; }        // 0..100, cap on CPU during scheduled scans (Windows default 50)
        public bool? ScanOnlyIfIdleEnabled { get; set; }      // run scheduled scans only while the PC is idle
        public bool? DisableCpuThrottleOnIdleScans { get; set; } // true = no throttle on idle scans (Windows default)
        public bool? RandomizeScheduleTaskTimes { get; set; }
        public bool? DisableCatchupQuickScan { get; set; }
        public bool? DisableCatchupFullScan { get; set; }
        public IReadOnlyList<string> ExclusionPaths { get; set; } = new string[0];

        public DefenderPrefs Clone() => new DefenderPrefs
        {
            ScanAvgCpuLoadFactor = ScanAvgCpuLoadFactor, ScanOnlyIfIdleEnabled = ScanOnlyIfIdleEnabled,
            DisableCpuThrottleOnIdleScans = DisableCpuThrottleOnIdleScans, RandomizeScheduleTaskTimes = RandomizeScheduleTaskTimes,
            DisableCatchupQuickScan = DisableCatchupQuickScan, DisableCatchupFullScan = DisableCatchupFullScan,
            ExclusionPaths = ExclusionPaths.ToList(),
        };

        // The low-impact target OpTicX applies: cap scan CPU, scan only when idle, keep the idle throttle, spread the
        // scheduled times. Nothing here turns protection off; it only reduces the cost of scheduled scans.
        public static readonly DefenderPrefs LowImpact = new DefenderPrefs
        {
            ScanAvgCpuLoadFactor = 20, ScanOnlyIfIdleEnabled = true, DisableCpuThrottleOnIdleScans = false,
            RandomizeScheduleTaskTimes = true, DisableCatchupQuickScan = true, DisableCatchupFullScan = true,
        };
    }

    // Live cost of Defender's engine process right now (read-only; from the process, not WMI).
    public class DefenderActivity
    {
        public bool Running { get; set; }
        public long WorkingSetBytes { get; set; }
        public double CpuSeconds { get; set; }   // total processor time used since the process started
        public bool HighActivity { get; set; }   // working set clearly above the usual idle footprint
    }

    public enum DefenderState
    {
        Unknown,        // could not read
        Active,         // antivirus on, real-time protection on, Normal mode
        RealtimeOff,    // antivirus on but real-time protection off
        Passive,        // another antivirus is primary; Defender runs in passive/SxS mode
        ThirdParty,     // a non-Defender antivirus is registered and enabled
        Disabled,       // Defender is not providing protection (services off / WMI gone)
    }

    // Read-only verdict built from a DefenderReadings. The ViewModel maps this plus Tamper to the on-screen states.
    public class DefenderAssessment
    {
        public DefenderState State { get; set; }
        public bool? TamperProtection { get; set; }
        public bool? RealTime { get; set; }
        public string RunningMode { get; set; }
        public string OtherAntivirusName { get; set; } // the active non-Defender AV, if any
        public bool HasActiveOtherAntivirus { get; set; }

        public static DefenderAssessment Evaluate(DefenderReadings r)
        {
            if (r == null) return new DefenderAssessment { State = DefenderState.Unknown };
            var other = (r.Others ?? new OtherAntivirus[0]).FirstOrDefault(o => o.Enabled);
            var a = new DefenderAssessment
            {
                TamperProtection = r.IsTamperProtected,
                RealTime = r.RealTimeProtectionEnabled,
                RunningMode = r.RunningMode,
                OtherAntivirusName = other?.Name,
                HasActiveOtherAntivirus = other != null,
            };
            var passive = r.RunningMode != null &&
                (r.RunningMode.IndexOf("Passive", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!r.WmiAvailable || r.AntivirusEnabled == false) a.State = DefenderState.Disabled;
            else if (passive) a.State = DefenderState.Passive;
            else if (other != null) a.State = DefenderState.ThirdParty;
            else if (r.AntivirusEnabled == true && r.RealTimeProtectionEnabled == false) a.State = DefenderState.RealtimeOff;
            else if (r.AntivirusEnabled == true) a.State = DefenderState.Active;
            else a.State = DefenderState.Unknown;
            return a;
        }
    }
}
