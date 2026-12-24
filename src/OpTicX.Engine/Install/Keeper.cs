using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.Engine.Install
{
    public class KeepResult { public List<string> Back = new List<string>(), Failed = new List<string>(); public int Driver; }

    /// <summary>Puts back what Windows, one of its updates or a new driver undid. Only what OpTicX left on, and once each time it runs.</summary>
    public static class Keeper
    {
        /// <summary>Left to the user, who sees them as undone: protections (whoever turned the antivirus back on may have meant it)
        /// and apps (installing one by hand looks the same as Windows bringing it back).</summary>
        public static bool Asks(TweakDefinition t) => t.Category == "security" || t.Changes?.Any(c => c.Appx != null) == true;

        /// <summary>states: read a moment ago, so only what is undone gets looked at again; null = reads every option.</summary>
        public static KeepResult Run(CliContext ctx, ICollection<string> undone = null)
        {
            var res = new KeepResult();
            var kept = ctx.Engine?.Kept;
            if (kept == null) return res;
            Action<string> log = m => { try { ctx.Log?.Invoke(m); } catch (Exception) { } };
            foreach (var t in ctx.Catalog.Tweaks.Where(t => t.Id != null && t.Type == "toggle" && !Asks(t) && undone?.Contains(t.Id) != false))
                try
                {
                    if (!ctx.Engine.Look(t).Known || OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands)) continue;
                    ctx.Engine.Apply(t);
                    (ctx.Engine.Detect(t) == TweakState.Applied ? res.Back : res.Failed).Add(t.Id);
                }
                catch (Exception e) { res.Failed.Add(t.Id); log("error | keep | " + t.Id + " | " + e.Message); }
            try { res.Driver += ctx.NvidiaProfile?.Keep() ?? 0; } catch (Exception e) { log("error | keep | nvidia-profile | " + e.Message); }
            try { res.Driver += ctx.Radeon?.Keep() ?? 0; } catch (Exception e) { log("error | keep | radeon | " + e.Message); }
            foreach (var id in res.Back) ctx.Activity?.Append(ActivityKind.Apply, id, true, "keep");
            if (res.Back.Count + res.Failed.Count + res.Driver > 0) log("keep | again: " + string.Join(",", res.Back) + " | driver settings " + res.Driver + " | failed: " + string.Join(",", res.Failed));
            return res;
        }
    }
}
