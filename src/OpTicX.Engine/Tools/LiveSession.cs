using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>
    /// "Live mode": options that help while recording or streaming, on only for that time. What it changed is written to a file first,
    /// so it can be put back even if the PC is turned off halfway.
    /// </summary>
    public class LiveSession
    {
        // Nothing here lowers security, and nothing needs a restart.
        static readonly string[] On = { "audio-ducking-off", "gamedvr-off", "opticx-power-plan" }, OnStream = { "delivery-optimization-off" }, Off = { "discord-low-priority" };

        readonly CliContext ctx;
        readonly string file;
        public LiveSession(CliContext ctx, string file) { this.ctx = ctx; this.file = file; }

        public bool Active => File.Exists(file);

        string[] Lines() => Active ? File.ReadAllLines(file) : new string[0];
        public bool Streaming => Lines().FirstOrDefault() == "stream";
        /// <summary>Ids it turned on (true) and off (false). What was already that way is not here.</summary>
        public IReadOnlyList<KeyValuePair<string, bool>> Changed => Lines().Skip(1).Where(l => l.Length > 1).Select(l => new KeyValuePair<string, bool>(l.Substring(1), l[0] == '+')).ToList();

        Catalog.TweakDefinition Tweak(string id) => ctx.Catalog.Tweaks.FirstOrDefault(t => t.Id == id);

        /// <summary>Returns the ids that could not be changed.</summary>
        public IReadOnlyList<string> Start(bool stream)
        {
            var failed = new List<string>();
            if (Active) return failed;
            (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(file));
            SafeFile.WriteLines(file, new[] { stream ? "stream" : "record" });
            foreach (var id in On.Concat(stream ? OnStream : new string[0]).Concat(Off))
            {
                var t = Tweak(id);
                if (t == null) continue;
                var on = !Off.Contains(id);
                try
                {
                    // Half applied = the user changed part of it by hand: leave it alone. Another plan of the same group is the user's choice too.
                    if (ctx.Engine.Detect(t) != (on ? TweakState.NotApplied : TweakState.Applied)) continue;
                    if (on && OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands)) continue;
                    if (on && t.Exclusive != null && ctx.Catalog.Tweaks.Any(o => o.Id != id && o.Exclusive == t.Exclusive && ctx.Engine.Detect(o) != TweakState.NotApplied && ctx.Engine.Detect(o) != TweakState.NotCompatible)) continue;
                    SafeFile.WriteLines(file, Lines().Concat(new[] { (on ? "+" : "-") + id }));
                    if (on) ctx.Engine.Apply(t); else ctx.Engine.Revert(t);
                }
                catch (Exception e) { failed.Add(id); ctx.Log?.Invoke("error | live | " + id + " | " + e.Message); }
            }
            return failed;
        }

        /// <summary>Puts everything back. What fails stays in the file for the next try and is returned.</summary>
        public IReadOnlyList<string> End()
        {
            if (!Active) return new string[0];
            var failed = new List<string>();
            foreach (var c in Changed)
            {
                var t = Tweak(c.Key);
                if (t == null) continue;
                try
                {
                    if (!c.Value) { if (ctx.Engine.Detect(t) == TweakState.NotApplied) ctx.Engine.Apply(t); }
                    else if (ctx.Engine.HasOriginals(t) && !NowInProfile(t)) ctx.Engine.Revert(t);
                }
                catch (Exception e) { failed.Add((c.Value ? "+" : "-") + c.Key); ctx.Log?.Invoke("error | live | " + c.Key + " | " + e.Message); }
            }
            if (failed.Count == 0) File.Delete(file);
            else SafeFile.WriteLines(file, new[] { Lines().First() }.Concat(failed));
            return failed.Select(f => f.Substring(1)).ToList();
        }

        /// <summary>"Revert all" already put everything back.</summary>
        public void Forget() { if (Active) File.Delete(file); }

        // A profile applied during the session counts on this option from now on.
        bool NowInProfile(Catalog.TweakDefinition t) => t.Profiles != null && ctx.ProfileFile != null && File.Exists(ctx.ProfileFile)
            && File.GetLastWriteTimeUtc(ctx.ProfileFile) > File.GetCreationTimeUtc(file) && t.Profiles.Contains(File.ReadAllText(ctx.ProfileFile).Trim());
    }
}
