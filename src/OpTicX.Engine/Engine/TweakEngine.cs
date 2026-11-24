using System;
using System.Collections.Generic;
using System.Linq;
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

        public TweakEngine(BackupStore backup, Func<TweakDefinition, IReadOnlyList<IChange>> resolveChanges,
            Func<TweakDefinition, bool> isCompatible, Action<string> log)
        { _backup = backup; _resolve = resolveChanges; _isCompatible = isCompatible; _log = log; }

        public TweakState Detect(TweakDefinition t)
        {
            if (!_isCompatible(t)) return TweakState.NotCompatible;
            var changes = _resolve(t);
            if (changes.Any(c => !c.TargetExists())) return TweakState.NotCompatible;
            var applied = changes.Count(c => c.ReadCurrent() == c.AppliedValue);
            return applied == changes.Count ? TweakState.Applied : applied == 0 ? TweakState.NotApplied : TweakState.Partial;
        }

        // Per change: read current -> save backup -> write. Errors propagate; nothing after a failure is written.
        public void Apply(TweakDefinition t)
        {
            if (Detect(t) == TweakState.NotCompatible) return;
            foreach (var c in _resolve(t))
            {
                var current = c.ReadCurrent();
                if (current == c.AppliedValue) continue;
                _backup.SaveIfAbsent(c.Scope, c.Key, current);
                Write("apply", t, c, current, c.AppliedValue);
            }
        }

        public void Revert(TweakDefinition t)
        {
            foreach (var c in _resolve(t))
            {
                if (!c.TargetExists()) continue;
                var current = c.ReadCurrent();
                if (current == c.AppliedValue)
                {
                    var target = _backup.TryGet(c.Scope, c.Key, out var saved) ? saved : c.DefaultValue;
                    Write("revert", t, c, current, target);
                }
                _backup.Remove(c.Scope, c.Key);
            }
        }

        public void RestoreDefaults(TweakDefinition t)
        {
            foreach (var c in _resolve(t))
            {
                if (!c.TargetExists()) continue;
                Write("restore-defaults", t, c, c.ReadCurrent(), c.DefaultValue);
                _backup.Remove(c.Scope, c.Key);
            }
        }

        private void Write(string action, TweakDefinition t, IChange c, string before, string after)
        {
            c.Write(after);
            _log($"{action} | {t.Id} | {c.Key} | {before} -> {after}");
        }
    }
}
