using System.Collections.Generic;

namespace OpTicX.Engine.Hardware
{
    // Microsoft Defender as OpTicX talks to it: read-only status and preferences, plus the supported writes
    // (Set-MpPreference, Add/Remove-MpPreference). Implemented by WindowsDefender on a real PC and by a fake in tests.
    // Nothing here disables Defender or touches Tamper Protection: it only tunes documented scan preferences.
    public interface IDefender
    {
        // Defender's own WMI namespace answers (false once its services/WMI are gone).
        bool Available { get; }
        DefenderReadings ReadStatus();
        DefenderPrefs ReadPrefs();
        DefenderActivity ReadActivity();
        // Writes only the non-null fields of target, each with Set-MpPreference. Throws with Windows' reason on failure.
        void ApplyPrefs(DefenderPrefs target);
        void AddExclusion(string path);
        void RemoveExclusion(string path);
    }
}
