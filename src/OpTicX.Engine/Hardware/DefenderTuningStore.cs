using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpTicX.Engine.Hardware
{
    /// <summary>The "Optimize Defender consumption" feature: applies documented low-impact scan preferences and, when
    /// asked, folder exclusions, remembering exactly what each was so Undo puts it all back. It never turns Defender
    /// off, never touches Tamper Protection, and never overwrites an exclusion the user already had.</summary>
    public class DefenderTuningStore
    {
        const string Head = "defender-tune\t2";
        readonly Lazy<IDefender> found;
        IDefender Dfn => found.Value;
        readonly string file;
        readonly Action<string> ensureDir;

        public DefenderTuningStore(IDefender defender, string file, Action<string> ensureDir = null) : this(() => defender, file, ensureDir) { }
        public DefenderTuningStore(Func<IDefender> find, string file, Action<string> ensureDir = null)
        {
            found = new Lazy<IDefender>(find); this.file = file; this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d));
        }

        public bool Available { get { try { return Dfn != null && Dfn.Available; } catch { return false; } } }
        /// <summary>True once OpTicX has saved an original to put back (scan prefs tuned and/or an exclusion it added).</summary>
        public bool Optimized => File.Exists(file);

        public DefenderAssessment Status() => DefenderAssessment.Evaluate(Dfn.ReadStatus());
        public DefenderPrefs CurrentPrefs() => Dfn.ReadPrefs();
        public DefenderActivity Activity() => Dfn.ReadActivity();

        /// <summary>Caps scan CPU, scans only when idle and spreads scheduled times. Remembers the values from before (once),
        /// applies the low-impact set, then reads them back and throws if Windows did not take them.</summary>
        public void Optimize()
        {
            if (!Available) throw new InvalidOperationException("Microsoft Defender no está disponible en este equipo");
            var state = Load();
            // Keep the real original: only record it the first time, never overwrite an earlier saved value.
            if (state.Prefs == null) { state.Prefs = Dfn.ReadPrefs(); Save(state); }
            Dfn.ApplyPrefs(DefenderPrefs.LowImpact);
            Verify(DefenderPrefs.LowImpact);
        }

        /// <summary>Puts the saved scan preferences back and removes only the exclusions OpTicX added, then forgets them.</summary>
        public void Undo()
        {
            if (!Optimized) return;
            var state = Load();
            foreach (var p in state.AddedExclusions.ToList())
            {
                try { Dfn.RemoveExclusion(p); } catch { /* already gone: leave the rest to run */ }
            }
            if (state.Prefs != null) { Dfn.ApplyPrefs(state.Prefs); Verify(state.Prefs); }
            Forget();
        }

        /// <summary>Adds a folder exclusion after checking it is specific and safe, and records it so Undo can remove it.</summary>
        public void AddExclusion(string path)
        {
            GuardExclusion(path);
            var full = Normalize(path);
            var state = Load();
            if (!state.AddedExclusions.Any(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase)))
            {
                Dfn.AddExclusion(full);
                state.AddedExclusions.Add(full);
                Save(state);
            }
        }

        /// <summary>Removes an exclusion OpTicX added earlier. Leaves exclusions the user set by hand untouched.</summary>
        public void RemoveExclusion(string path)
        {
            var full = Normalize(path);
            var state = Load();
            var mine = state.AddedExclusions.FirstOrDefault(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase));
            if (mine == null) throw new InvalidOperationException("OpTicX no añadió esa exclusión; quítala desde Seguridad de Windows");
            Dfn.RemoveExclusion(mine);
            state.AddedExclusions.Remove(mine);
            if (state.Prefs == null && state.AddedExclusions.Count == 0) Forget(); else Save(state);
        }

        public IReadOnlyList<string> AddedExclusions() => Load().AddedExclusions;
        public DefenderPrefs SavedOriginal() => Load().Prefs;

        // Rejects anything that would weaken protection too broadly: empty, a drive root, a system or whole-profile folder,
        // the user's Downloads/Desktop/Documents, wildcards, or a path with no real sub-folder. Specific game/app folders pass.
        public static void GuardExclusion(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Escribe una carpeta concreta");
            if (path.IndexOf('\'') >= 0 || path.IndexOf('*') >= 0 || path.IndexOf('?') >= 0) throw new ArgumentException("La exclusión debe ser una carpeta concreta, sin comodines");
            // A bare drive ("C:" or "C:\") must be rejected before Path.GetFullPath, which would turn "C:" into the current folder.
            var raw = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')).TrimEnd('\\');
            if (System.Text.RegularExpressions.Regex.IsMatch(raw, @"^[A-Za-z]:$")) throw new ArgumentException("No se puede excluir la raíz de una unidad");
            var full = Normalize(path);
            if (full.StartsWith(@"\\")) throw new ArgumentException("No se permite excluir rutas de red");
            if (!System.Text.RegularExpressions.Regex.IsMatch(full, @"^[A-Za-z]:\\")) throw new ArgumentException("Usa una ruta local completa, por ejemplo D:\\Juegos\\MiJuego");
            var parts = full.Substring(3).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) throw new ArgumentException("Elige una subcarpeta concreta, no la raíz de una unidad ni una carpeta de primer nivel");
            foreach (var banned in Banned())
                if (full.Equals(banned, StringComparison.OrdinalIgnoreCase) || full.StartsWith(banned + "\\", StringComparison.OrdinalIgnoreCase) || banned.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Esa carpeta es del sistema o demasiado amplia para excluirla");
        }

        static IEnumerable<string> Banned()
        {
            string E(Environment.SpecialFolder f) { try { return Normalize(Environment.GetFolderPath(f)); } catch { return null; } }
            var win = Normalize(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            var list = new List<string>
            {
                win, Normalize(Environment.GetFolderPath(Environment.SpecialFolder.System)),
                E(Environment.SpecialFolder.ProgramFiles), E(Environment.SpecialFolder.ProgramFilesX86),
                E(Environment.SpecialFolder.CommonApplicationData), E(Environment.SpecialFolder.UserProfile),
                E(Environment.SpecialFolder.Desktop), E(Environment.SpecialFolder.MyDocuments),
                E(Environment.SpecialFolder.ApplicationData), E(Environment.SpecialFolder.LocalApplicationData),
            };
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile))
            {
                list.Add(Normalize(Path.Combine(profile, "Downloads")));
                list.Add(Normalize(Path.GetDirectoryName(profile))); // C:\Users
            }
            return list.Where(x => x != null).Distinct();
        }

        static string Normalize(string path)
        {
            var p = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            try { p = Path.GetFullPath(p); } catch { }
            return p.TrimEnd('\\');
        }

        void Verify(DefenderPrefs target)
        {
            var now = Dfn.ReadPrefs();
            string Bad(string n, object want, object got) => want == null || Equals(want, got) ? null : n + " (pedido " + want + ", quedó " + (got?.ToString() ?? "sin valor") + ")";
            var problems = new[]
            {
                Bad("ScanAvgCPULoadFactor", target.ScanAvgCpuLoadFactor, now.ScanAvgCpuLoadFactor),
                Bad("ScanOnlyIfIdleEnabled", target.ScanOnlyIfIdleEnabled, now.ScanOnlyIfIdleEnabled),
                Bad("DisableCpuThrottleOnIdleScans", target.DisableCpuThrottleOnIdleScans, now.DisableCpuThrottleOnIdleScans),
            }.Where(x => x != null).ToList();
            if (problems.Count > 0) throw new InvalidOperationException("Windows no aplicó: " + string.Join("; ", problems));
        }

        class State { public DefenderPrefs Prefs; public List<string> AddedExclusions = new List<string>(); }

        State Load()
        {
            var s = new State();
            if (!File.Exists(file)) return s;
            var lines = File.ReadAllLines(file);
            if (lines.Length == 0 || lines[0] != Head) return s;
            foreach (var line in lines.Skip(1))
            {
                var t = line.Split('\t');
                if (t.Length < 2) continue;
                switch (t[0])
                {
                    case "cpu": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.ScanAvgCpuLoadFactor = ParseInt(t[1]); break;
                    case "idle": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.ScanOnlyIfIdleEnabled = ParseBool(t[1]); break;
                    case "throttle": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.DisableCpuThrottleOnIdleScans = ParseBool(t[1]); break;
                    case "rand": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.RandomizeScheduleTaskTimes = ParseBool(t[1]); break;
                    case "catchq": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.DisableCatchupQuickScan = ParseBool(t[1]); break;
                    case "catchf": s.Prefs = s.Prefs ?? new DefenderPrefs(); s.Prefs.DisableCatchupFullScan = ParseBool(t[1]); break;
                    case "excl": s.AddedExclusions.Add(t[1]); break;
                }
            }
            return s;
        }

        void Save(State s)
        {
            ensureDir(Path.GetDirectoryName(file));
            var lines = new List<string> { Head };
            var p = s.Prefs;
            if (p != null)
            {
                if (p.ScanAvgCpuLoadFactor.HasValue) lines.Add("cpu\t" + p.ScanAvgCpuLoadFactor.Value.ToString(CultureInfo.InvariantCulture));
                if (p.ScanOnlyIfIdleEnabled.HasValue) lines.Add("idle\t" + p.ScanOnlyIfIdleEnabled.Value);
                if (p.DisableCpuThrottleOnIdleScans.HasValue) lines.Add("throttle\t" + p.DisableCpuThrottleOnIdleScans.Value);
                if (p.RandomizeScheduleTaskTimes.HasValue) lines.Add("rand\t" + p.RandomizeScheduleTaskTimes.Value);
                if (p.DisableCatchupQuickScan.HasValue) lines.Add("catchq\t" + p.DisableCatchupQuickScan.Value);
                if (p.DisableCatchupFullScan.HasValue) lines.Add("catchf\t" + p.DisableCatchupFullScan.Value);
            }
            foreach (var e in s.AddedExclusions) lines.Add("excl\t" + e);
            File.WriteAllLines(file + ".new", lines);
            if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
        }

        public void Forget() { if (File.Exists(file)) File.Delete(file); }

        static int? ParseInt(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : (int?)null;
        static bool? ParseBool(string s) => bool.TryParse(s, out var v) ? v : (bool?)null;
    }
}
