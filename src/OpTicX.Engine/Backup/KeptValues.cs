using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Backup
{
    /// <summary>The last value OpTicX itself left in each place. It tells what Windows undid from what the user or another OpTicX page changed,
    /// so only the first is put back. Never throws: without it everything else still works.</summary>
    public class KeptValues
    {
        // The registry goes back with a restore point and these files do not: a stamp in both tells when that happened.
        const string StampKey = "stamp", StampName = "KeepStamp", StampPath = @"SOFTWARE\OpTicXoptimizer";
        readonly BackupStore store;
        readonly IRegistry registry;
        readonly Action<string> log;
        readonly Dictionary<Scope, Stopwatch> stamped = new Dictionary<Scope, Stopwatch>();

        public KeptValues(BackupStore store, IRegistry registry, Action<string> log = null) { this.store = store; this.registry = registry; this.log = log; }

        static string Root(Scope s) => (s == Scope.Machine ? @"HKLM\" : @"HKCU\") + StampPath;

        public string Get(Scope scope, string key) { string v = null; Safe(scope, () => store.TryGet(scope, key, out v)); return v; }

        public void Set(Scope scope, string key, string value) => Set(scope, new[] { new KeyValuePair<string, string>(key, value) });

        public void Set(Scope scope, IReadOnlyCollection<KeyValuePair<string, string>> values)
        {
            if (values.Count > 0) Safe(scope, () => store.Set(scope, Stamp(scope).Concat(values)));
        }

        public void Remove(Scope scope, string key) => Safe(scope, () => { if (store.TryGet(scope, key, out _)) store.Remove(scope, key); });

        /// <summary>Something is written down.</summary>
        public bool Any { get { var any = false; foreach (var s in new[] { Scope.Machine, Scope.User }) Safe(s, () => any |= store.Keys(s, "").Any(k => k != StampKey)); return any; } }

        public void Forget() { foreach (var s in new[] { Scope.Machine, Scope.User }) Forget(s); }
        void Forget(Scope s) => Safe(s, () => store.Clear(s));

        /// <summary>Windows went back to an earlier day (a restore point): whoever did that wants it so, and everything written down is forgotten.</summary>
        public bool ForgetIfRestored()
        {
            var back = false;
            foreach (var s in new[] { Scope.Machine, Scope.User })
                Safe(s, () =>
                {
                    if (!store.TryGet(s, StampKey, out var mine) || registry.GetValue(Root(s), StampName) as string == mine) return;
                    store.Clear(s); back = true;
                });
            if (back) log?.Invoke("keep | Windows was restored: nothing is put back");
            return back;
        }

        // A new one for every burst of changes, so a restore point made in between is noticed too.
        IEnumerable<KeyValuePair<string, string>> Stamp(Scope scope)
        {
            lock (stamped)
            {
                if (stamped.TryGetValue(scope, out var w) && w.ElapsedMilliseconds < 2000) return new KeyValuePair<string, string>[0];
                var stamp = Guid.NewGuid().ToString("N");
                registry.SetValue(Root(scope), StampName, stamp, Microsoft.Win32.RegistryValueKind.String);
                stamped[scope] = Stopwatch.StartNew();
                return new[] { new KeyValuePair<string, string>(StampKey, stamp) };
            }
        }

        void Safe(Scope scope, Action work)
        {
            try { work(); }
            catch (BackupCorruptException e) { log?.Invoke("keep | " + e.Message); try { store.Delete(scope); } catch (Exception) { } } // only a note of what was done: it fills up again
            catch (Exception e) { log?.Invoke("keep | " + e.Message); }
        }
    }
}
