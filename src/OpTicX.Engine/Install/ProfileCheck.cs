using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    public class ProfileConfirmation
    {
        public string Profile;
        public int Total;
        public List<string> Fixed = new List<string>(), Failed = new List<string>(); // option ids
        public int Kept => Total - Fixed.Count - Failed.Count;
    }

    /// <summary>What a profile left applied, written down so the first start after the restart can check that Windows kept it.</summary>
    public static class ProfileCheck
    {
        static string FileOf(CliContext ctx) => ctx?.ProfileFile == null ? null : Path.Combine(Path.GetDirectoryName(ctx.ProfileFile), "profile-check.txt");

        /// <summary>First line the profile, then one option per line.</summary>
        public static void Save(CliContext ctx, string profile, IEnumerable<string> ids)
        {
            var file = FileOf(ctx);
            if (file == null || string.IsNullOrEmpty(profile)) return;
            (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(file));
            SafeFile.WriteLines(file, new[] { profile }.Concat(ids));
        }

        static DateTime Boot() => DateTime.UtcNow - TimeSpan.FromSeconds(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

        /// <summary>There is something to check and Windows has started again since it was written.</summary>
        public static bool IsDue(CliContext ctx, DateTime? bootUtc = null)
        {
            try { var f = FileOf(ctx); return f != null && File.Exists(f) && File.GetLastWriteTimeUtc(f) < (bootUtc ?? Boot()); }
            catch (Exception) { return false; }
        }

        /// <summary>Reads every option again and applies once more what Windows undid. Null = nothing to check. The note goes first: whatever happens, this runs once.</summary>
        public static ProfileConfirmation Run(CliContext ctx)
        {
            Action<string> log = m => { try { ctx.Log?.Invoke(m); } catch { } };
            string[] lines;
            try { var f = FileOf(ctx); lines = File.ReadAllLines(f); File.Delete(f); }
            catch (Exception e) { log("error | profile-check | " + e.Message); return null; }
            if (lines.Length == 0) return null;
            var ids = new HashSet<string>(lines.Skip(1), StringComparer.Ordinal);
            var res = new ProfileConfirmation { Profile = lines[0].Trim() };
            foreach (var t in ctx.Catalog.Tweaks.Where(t => t.Id != null && ids.Contains(t.Id)))
            {
                if (OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands)) continue; // chosen after the profile
                res.Total++;
                try
                {
                    if (ctx.Engine.Detect(t) == TweakState.Applied) continue;
                    ctx.Engine.Apply(t);
                    (ctx.Engine.Detect(t) == TweakState.Applied ? res.Fixed : res.Failed).Add(t.Id);
                }
                catch (Exception e) { res.Failed.Add(t.Id); log("error | profile-check | " + t.Id + " | " + e.Message); }
            }
            log("profile-check | " + res.Profile + " | " + res.Kept + " kept | again: " + string.Join(",", res.Fixed) + " | failed: " + string.Join(",", res.Failed));
            try { ctx.Activity?.Append(ActivityKind.ProfileChange, res.Profile, res.Failed.Count == 0, (res.Total - res.Failed.Count) + "/" + res.Total + " confirmadas"); } catch { }
            return res;
        }
    }
}
