using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Power
{
    // Backup keys (4-part, active scheme) written by the power settings screen, and the changes that revert them.
    public static class PowerBackupKeys
    {
        public static IReadOnlyList<string> Saved(TweakEngine engine) =>
            engine.SavedKeys(Scope.Machine, "power-setting:").Where(k => k.Split(':').Length == 4).Concat(engine.SavedKeys(Scope.Machine, "power-attr:")).ToList();

        // Only well-formed keys with GUID parts become changes (the parts end up in powercfg arguments).
        public static IChange ChangeFor(string key, ICommandRunner commands, IRegistry registry)
        {
            var p = key.Split(':');
            Guid g;
            if (p.Length == 4 && p[0] == "power-setting" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g) && (p[3] == "ac" || p[3] == "dc"))
                return new PowerSettingChange(new PowerSettingSpec { Subgroup = p[1], Setting = p[2], Mode = p[3] }, commands);
            if (p.Length == 3 && p[0] == "power-attr" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g))
                return new PowerAttributeChange(p[1], p[2], registry);
            return null;
        }
    }
}
