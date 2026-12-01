using System.Collections.Generic;

namespace OpTicX.Engine.Power
{
    public interface IPowerSettingsReader
    {
        // Reads the active power scheme. Never writes. A setting that fails is skipped and reported in errors.
        IReadOnlyList<PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors);
    }
}
