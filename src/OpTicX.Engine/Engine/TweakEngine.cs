using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;

namespace OpTicX.Engine.Engine
{
    public enum TweakState { Applied, NotApplied, Partial, NotCompatible }

    public class TweakEngine
    {
        private readonly BackupStore _backup;
        private readonly Func<TweakDefinition, IReadOnlyList<IChange>> _resolve;
        private readonly Func<TweakDefinition, bool> _isCompatible;
        private readonly Action<string> _log;
        private readonly Func<bool> _runningAsSystem;

        // runningAsSystem: null = WindowsIdentity.GetCurrent().IsSystem.
        public TweakEngine(BackupStore backup, Func<TweakDefinition, IReadOnlyList<IChange>> resolveChanges,
            Func<TweakDefinition, bool> isCompatible, Action<string> log, Func<bool> runningAsSystem = null)
        {
            _backup = backup; _resolve = resolveChanges; _isCompatible = isCompatible; _log = log;
            _runningAsSystem = runningAsSystem ?? (() => { using (var id = WindowsIdentity.GetCurrent()) return id.IsSystem; });
        }

        // The catalog, so Apply can find the other tweaks of an Exclusive group; null = no groups.
        public IReadOnlyList<TweakDefinition> Tweaks { get; set; }

        // Stops an undo that would leave hardware without its driver: throws with the reason.
        public Action<TweakDefinition> BeforeUndo { get; set; }

        // The original of something that no longer exists.
        public void ForgetSaved(IChange c) => _backup.Remove(c.Scope, c.Key);

        public TweakState Detect(TweakDefinition t)
        {
            if (!_isCompatible(t)) return TweakState.NotCompatible;
            if (t.Type == "info") return TweakState.NotApplied; // explanation only, nothing to apply
            var changes = _resolve(t);
            if (t.Type == "toggle" && changes.Count == 0) return TweakState.NotCompatible;
            if (changes.Any(c => !c.TargetExists())) return TweakState.NotCompatible;
            var applied = changes.Count(c => c.ReadCurrent() == c.AppliedValue);
            return applied == changes.Count ? TweakState.Applied : applied == 0 ? TweakState.NotApplied : TweakState.Partial;
        }

        // True when a saved original exists for any change of t. Reads no system state beyond resolveChanges.
        public bool HasOriginals(TweakDefinition t) => _resolve(t).Any(c => _backup.TryGet(c.Scope, c.Key, out _));

        /// <summary>Windows already brings all of it on: nothing to apply, and an undo would do nothing.</summary>
        public bool FromWindows(TweakDefinition t) { var l = _resolve(t); return l.Count > 0 && l.All(c => c is IFromWindows w && w.FromWindows); }

        // Per change: read current -> save backup -> write. Errors propagate; nothing after a failure is written.
        // Returns false (and logs a skip) when the tweak is not compatible.
        public bool Apply(TweakDefinition t)
        {
            // Withdrawn options (Defender kept on): whoever applied one can still undo it, nobody applies it again.
            if (t.Conditions != null && t.Conditions.Contains("undo-only"))
            {
                _log("skip | " + t.Id + " | withdrawn, undo only");
                return false;
            }
            if (Detect(t) == TweakState.NotCompatible)
            {
                _log("skip | " + t.Id + " | not compatible");
                return false;
            }
            // Undone before anything of t is written, so a failure here leaves t untouched.
            if (t.Exclusive != null && Tweaks != null)
                foreach (var other in Tweaks.Where(o => o.Id != t.Id && o.Exclusive == t.Exclusive && Detect(o) is var s && (s == TweakState.Applied || s == TweakState.Partial)).ToList())
                    Revert(other);
            foreach (var c in Changes(t))
            {
                var current = c.ReadCurrent();
                if (current == c.AppliedValue) continue;
                var hadBackup = _backup.TryGet(c.Scope, c.Key, out _);
                _backup.SaveIfAbsent(c.Scope, c.Key, current);
                try { Write("apply", t, c, current, c.AppliedValue); }
                catch
                {
                    // A write that failed halfway (e.g. netsh's second call) still changed the value: keep the original.
                    string after; try { after = c.ReadCurrent(); } catch { after = null; }
                    if (!hadBackup && after == current) _backup.Remove(c.Scope, c.Key);
                    throw;
                }
            }
            return true;
        }

        // Single-change API (power settings screen): same backup keys as tweaks, so Revert of a tweak still finds the original.
        public void SetValue(IChange c, string value, string source)
        {
            var current = c.ReadCurrent();
            if (current == value) return;
            _backup.SaveIfAbsent(c.Scope, c.Key, current);
            WriteChange("set", source, c, current, value);
        }

        // Saved-original keys with the prefix (power screen's restore-all).
        public IReadOnlyList<string> SavedKeys(Scope scope, string prefix) => _backup.Keys(scope, prefix);

        // The original RevertValue would put back (false = none saved).
        public bool TryGetSaved(IChange c, out string value) => _backup.TryGet(c.Scope, c.Key, out value);

        // False (nothing written) when no original was saved.
        public bool RevertValue(IChange c, string source)
        {
            if (!_backup.TryGet(c.Scope, c.Key, out var saved)) return false;
            WriteChange("revert", source, c, c.ReadCurrent(), saved);
            _backup.Remove(c.Scope, c.Key);
            return true;
        }

        public void ResetValue(IChange c, string windowsDefault, string source)
        {
            WriteChange("restore-defaults", source, c, c.ReadCurrent(), windowsDefault);
            _backup.Remove(c.Scope, c.Key);
        }

        // Single function (spec 5.3): a change already at the applied value with no saved original gets the Windows default.
        public void Revert(TweakDefinition t) => Revert(t, false);

        // Bulk reverts (--revert-all, profile change): only changes with a saved original; never touches what OpTicX did not change.
        public void RevertSaved(TweakDefinition t) => Revert(t, true);

        private void Revert(TweakDefinition t, bool savedOnly)
        {
            if (!savedOnly || HasOriginals(t)) BeforeUndo?.Invoke(t);
            foreach (var c in Changes(t))
            {
                var hasSaved = _backup.TryGet(c.Scope, c.Key, out var saved);
                if ((savedOnly && !hasSaved) || !c.TargetExists()) continue;
                var current = c.ReadCurrent();
                // A saved original wins even if SetValue changed the value since Apply.
                if (hasSaved) Write("revert", t, c, current, saved);
                else if (current == c.AppliedValue) Write("revert", t, c, current, c.DefaultValue);
                _backup.Remove(c.Scope, c.Key);
            }
        }

        public void RestoreDefaults(TweakDefinition t)
        {
            BeforeUndo?.Invoke(t);
            foreach (var c in Changes(t))
            {
                if (!c.TargetExists()) continue;
                Write("restore-defaults", t, c, c.ReadCurrent(), c.DefaultValue);
                _backup.Remove(c.Scope, c.Key);
            }
        }

        // Changes to write, refusing HKCU ones under LocalSystem (HKCU would be the SYSTEM profile, not the user's).
        private IReadOnlyList<IChange> Changes(TweakDefinition t)
        {
            var changes = _resolve(t);
            if (changes.Any(c => c.Scope == Scope.User) && _runningAsSystem())
                throw new InvalidOperationException("tweak " + t.Id + " changes HKCU, and HKCU would target the SYSTEM profile; run as the logged-in user");
            return changes;
        }

        private void Write(string action, TweakDefinition t, IChange c, string before, string after) => WriteChange(action, t.Id, c, before, after);

        private void WriteChange(string action, string source, IChange c, string before, string after)
        {
            if (before == after) return;
            c.Write(after);
            _log($"{action} | {source} | {c.Key} | {before} -> {after}");
        }
    }
}
