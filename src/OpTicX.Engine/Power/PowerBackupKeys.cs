using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Power
{
    // Backup keys (4-part = active scheme, 5-part = a named plan) written by the power settings screen, and the changes that revert them.
    // Named plans go back first: a 4-part original written by an older version is the older one, so it wins.
    public static class PowerBackupKeys
    {
        // An OpTicX plan's name | "balanced" | null (any other plan, written as the active one).
        public static string SchemeName(string guid) =>
            PowerSchemeChange.OwnPlans.FirstOrDefault(p => string.Equals(guid, p.Guid, StringComparison.OrdinalIgnoreCase))?.Alias
            ?? (string.Equals(guid, PowerSchemeChange.BalancedGuid, StringComparison.OrdinalIgnoreCase) ? "balanced" : null);

        public static IReadOnlyList<string> Saved(TweakEngine engine) =>
            engine.SavedKeys(Scope.Machine, "power-setting:").OrderByDescending(k => k.Split(':').Length).Concat(engine.SavedKeys(Scope.Machine, "power-attr:")).Concat(engine.SavedKeys(Scope.Machine, "power-scheme").Where(k => k == "power-scheme")).ToList();

        // Only well-formed keys with GUID parts become changes (the parts end up in powercfg arguments).
        public static IChange ChangeFor(string key, ICommandRunner commands, IRegistry registry)
        {
            var p = key.Split(':');
            Guid g;
            if (p.Length == 4 && p[0] == "power-setting" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g) && (p[3] == "ac" || p[3] == "dc"))
                return new PowerSettingChange(new PowerSettingSpec { Subgroup = p[1], Setting = p[2], Mode = p[3] }, commands);
            if (key == "power-scheme") return new PowerSchemeChange(new PowerSchemeSpec { Applied = "opticx", Default = "balanced" }, commands);
            if (p.Length == 5 && p[0] == "power-setting" && (PowerSchemeChange.Own(p[1]) != null || p[1] == "balanced") && Guid.TryParse(p[2], out g) && Guid.TryParse(p[3], out g) && (p[4] == "ac" || p[4] == "dc"))
                return new PowerSettingChange(new PowerSettingSpec { Scheme = p[1], Subgroup = p[2], Setting = p[3], Mode = p[4] }, commands);
            if (p.Length == 3 && p[0] == "power-attr" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g))
                return new PowerAttributeChange(p[1], p[2], registry);
            return null;
        }
    }
}
