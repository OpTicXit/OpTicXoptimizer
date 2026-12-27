using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    public class ReapplyResult
    {
        public int Applied;
        public List<string> Errors = new List<string>();
        public bool RestartRequested;
    }

    // After an important update, the saved profile is applied again (what the user has on, nothing they left
    // unticked), the boot guard runs, and Windows restarts.
    public static class ProfileReapply
    {
        // Raise this when a release must re-apply every user's profile.
        public static readonly Version RequiredSince = new Version(0, 7, 0);

        public static bool IsDue(string profileFile, string markerFile, Version requiredSince)
        {
            try
            {
                if (profileFile == null || !File.Exists(profileFile) || File.ReadAllText(profileFile).Trim().Length == 0) return false;
                Version done;
                return markerFile == null || !File.Exists(markerFile) || !Version.TryParse(File.ReadAllText(markerFile).Trim(), out done) || done < requiredSince;
            }
            catch { return false; } // unreadable profile: never restart the PC on a guess
        }

        public static void MarkDone(string markerFile, Version current, Action<string> ensureDir = null)
        {
            (ensureDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(markerFile));
            SafeFile.WriteText(markerFile, current.ToString(3));
        }

        // Never throws. The marker is written before the restart so a failure can never cause a restart loop.
        public static ReapplyResult Run(CliContext ctx, Version current, string restartText)
        {
            var res = new ReapplyResult();
            Action<string> log = m => { try { ctx.Log?.Invoke(m); } catch { } };
            string profile = null; var on = new List<string>();
            try
            {
                try { profile = File.ReadAllText(ctx.ProfileFile).Trim(); } catch (Exception e) { res.Errors.Add("profile: " + e.Message); }
                foreach (var t in ctx.Catalog.Tweaks.Where(t => t.Type == "toggle"))
                {
                    if (OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands)) { log("skip | " + t.Id + " | OpTicX Equilibrio is in use"); continue; }
                    try { if (ctx.Engine.HasOriginals(t) && ctx.Engine.Apply(t)) { res.Applied++; on.Add(t.Id); } }
                    catch (Exception e) { res.Errors.Add(t.Id + ": " + e.Message); log("error | reapply | " + t.Id + " | " + e.Message); }
                }
                try { BootGuard.Run(ctx.Commands, ctx.Registry, log); }
                catch (Exception e) { res.Errors.Add("boot-guard: " + e.Message); }
            }
            finally
            {
                try { MarkDone(ctx.ReapplyFile, current, ctx.EnsureDataDir); }
                catch (Exception e) { res.Errors.Add("marker: " + e.Message); log("error | reapply | marker | " + e.Message); }
            }
            try { ctx.Activity?.Append(ActivityKind.ProfileChange, string.IsNullOrEmpty(profile) ? "?" : profile, res.Errors.Count == 0, res.Applied + " reaplicadas"); } catch { }
            log("reapply | " + current.ToString(3) + " | applied " + res.Applied + " | errors " + res.Errors.Count);
            CheckLater(ctx, profile, on);
            Restart(ctx, restartText, res);
            return res;
        }

        /// <summary>After the restart the app opens and checks these again. Never throws.</summary>
        public static void CheckLater(CliContext ctx, string profile, IEnumerable<string> ids)
        {
            try { ProfileCheck.Save(ctx, profile, ids); ctx.OpenAtNextSignIn?.Invoke(); }
            catch (Exception e) { try { ctx.Log?.Invoke("error | profile-check | " + e.Message); } catch { } }
        }

        /// <summary>Asks Windows to restart in a few seconds with the given message. Never throws.</summary>
        public static void Restart(CliContext ctx, string restartText, ReapplyResult res, int seconds = 10)
        {
            try
            {
                var r = ctx.Commands.Run("shutdown.exe", "/r /t " + seconds + " /c \"" + (restartText ?? "").Replace("\"", "'") + "\"");
                res.RestartRequested = r.ExitCode == 0 || r.ExitCode == 1190; // 1190: one is already on its way
                if (!res.RestartRequested) res.Errors.Add("shutdown exit " + r.ExitCode);
            }
            catch (Exception e) { res.Errors.Add("shutdown: " + e.Message); }
        }

        /// <summary>After an update that adds settings to the user's profile: applies those new ones (not the ones the user had left out), keeps the boot menu usable and restarts Windows.</summary>
        public static ReapplyResult ApplyAdded(CliContext ctx, IEnumerable<string> added, string profile, Version current, string restartText)
        {
            var res = new ReapplyResult();
            Action<string> log = m => { try { ctx.Log?.Invoke(m); } catch { } };
            var ids = new HashSet<string>(added, StringComparer.Ordinal); var on = new List<string>();
            foreach (var t in ctx.Catalog.Tweaks.Where(t => ids.Contains(t.Id)))
            {
                try { if (!OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands) && ctx.Engine.Detect(t) == TweakState.NotApplied && ctx.Engine.Apply(t)) { res.Applied++; on.Add(t.Id); } }
                catch (Exception e) { res.Errors.Add(t.Id + ": " + e.Message); log("error | added | " + t.Id + " | " + e.Message); }
            }
            try { BootGuard.Run(ctx.Commands, ctx.Registry, log); } catch (Exception e) { res.Errors.Add("boot-guard: " + e.Message); }
            try { MarkDone(ctx.ReapplyFile, current, ctx.EnsureDataDir); } catch (Exception e) { log("error | added | marker | " + e.Message); }
            try { ctx.Activity?.Append(ActivityKind.ProfileChange, profile, res.Errors.Count == 0, res.Applied + " nuevas"); } catch { }
            log("added | " + current.ToString(3) + " | " + profile + " | applied " + res.Applied + " | errors " + res.Errors.Count);
            // Nothing new got applied (all incompatible or already on): no reason to restart the PC.
            if (res.Applied > 0) { CheckLater(ctx, profile, on); Restart(ctx, restartText, res); }
            return res;
        }
    }
}
