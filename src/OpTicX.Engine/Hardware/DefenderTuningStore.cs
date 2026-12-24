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
        /// <summary>The scan settings were changed by OpTicX and their originals are saved. An exclusion alone does not count.</summary>
        public bool Optimized => Load().Prefs != null;
        /// <summary>Anything of OpTicX's to put back: scan settings or exclusions.</summary>
        public bool HasChanges => File.Exists(file);
        /// <summary>Whether Windows still has the low-impact values, so the page never claims what is no longer true.</summary>
        public bool StillApplied(DefenderPrefs now) { var saved = Load().Prefs; return saved != null && Differences(TargetFor(saved), now).Count == 0; }

        public DefenderAssessment Status() => DefenderAssessment.Evaluate(Dfn.ReadStatus());
        public DefenderPrefs CurrentPrefs() => Dfn.ReadPrefs();
        public DefenderActivity Activity() => Dfn.ReadActivity();

        /// <summary>Caps scan CPU, scans only when idle and spreads scheduled times. Remembers the values from before (once),
        /// applies the low-impact set, then reads them back and throws if Windows did not take them.</summary>
        public void Optimize()
        {
            if (!Available) throw new InvalidOperationException("Microsoft Defender no está disponible en este equipo");
            var state = Load();
            var before = Dfn.ReadPrefs();
            if (before?.ScanAvgCpuLoadFactor == null) throw new InvalidOperationException("No se pudieron leer los ajustes de análisis de Defender; no se ha cambiado nada");
            var first = state.Prefs == null;
            if (first) { state.Prefs = before; Save(state); } // never overwrites an earlier original
            var target = TargetFor(state.Prefs);
            try { Dfn.ApplyPrefs(target); Verify(target); }
            catch
            {
                // Nothing moved: nothing to put back, so it must not look optimized.
                if (first && Differences(before, Dfn.ReadPrefs()).Count == 0) { state.Prefs = null; Store(state); }
                throw;
            }
        }

        /// <summary>Puts the saved scan settings back. Exclusions stay: they have their own button.</summary>
        public void UndoOptimize()
        {
            var state = Load();
            if (state.Prefs == null) return;
            Dfn.ApplyPrefs(state.Prefs); Verify(state.Prefs);
            state.Prefs = null; Store(state);
        }

        /// <summary>Everything back: scan settings and the exclusions OpTicX added. What could not be undone stays written down.</summary>
        public void Undo()
        {
            var failed = new List<string>();
            foreach (var p in Load().AddedExclusions.ToList())
                try { RemoveExclusion(p); } catch (Exception e) { failed.Add(p + ": " + e.Message); }
            UndoOptimize();
            if (failed.Count > 0) throw new InvalidOperationException("No se pudieron quitar estas exclusiones: " + string.Join("; ", failed));
        }

        /// <summary>Adds a folder exclusion after checking it is specific and safe, and records it so Undo can remove it.</summary>
        public void AddExclusion(string path)
        {
            GuardExclusion(path);
            var full = Normalize(path);
            if (Excluded(full)) throw new InvalidOperationException("Esa carpeta ya estaba excluida; no se ha cambiado nada"); // the user's own is never taken over
            var state = Load();
            // Written down first: a crash halfway still leaves the way back.
            if (!state.AddedExclusions.Contains(full, StringComparer.OrdinalIgnoreCase)) { state.AddedExclusions.Add(full); Save(state); }
            try { Dfn.AddExclusion(full); if (!Excluded(full)) throw new InvalidOperationException("Windows no añadió la exclusión"); }
            catch { if (!Excluded(full)) { state.AddedExclusions.Remove(full); Store(state); } throw; }
        }

        /// <summary>Removes an exclusion OpTicX added earlier. Leaves exclusions the user set by hand untouched.</summary>
        public void RemoveExclusion(string path)
        {
            var full = Normalize(path);
            var state = Load();
            var mine = state.AddedExclusions.FirstOrDefault(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase));
            if (mine == null) throw new InvalidOperationException("OpTicX no añadió esa exclusión; quítala desde Seguridad de Windows");
            if (Excluded(mine)) { Dfn.RemoveExclusion(mine); if (Excluded(mine)) throw new InvalidOperationException("Windows no quitó la exclusión"); }
            state.AddedExclusions.Remove(mine);
            Store(state);
        }

        bool Excluded(string full) => (Dfn.ReadPrefs()?.ExclusionPaths ?? new string[0]).Any(p => string.Equals(p.TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase));

        public IReadOnlyList<string> AddedExclusions() => Load().AddedExclusions;
        public DefenderPrefs SavedOriginal() => Load().Prefs;

        // Rejects anything that would weaken protection too broadly: empty, a drive root, a system or whole-profile folder,
        // the user's Downloads/Desktop/Documents, wildcards, or a path with no real sub-folder. Specific game/app folders pass.
        public static void GuardExclusion(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Escribe una carpeta concreta");
            // PowerShell also reads the curly quotes as quotes, so a path with any of them never reaches the command line.
            if (path.Trim().Trim('"').IndexOfAny("'\u2018\u2019\u201A\u201B\"\u201C\u201D\u201E*?<>|\r\n\t".ToCharArray()) >= 0) throw new ArgumentException("La exclusión debe ser una carpeta concreta, sin comodines ni comillas");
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

        // Only what this Windows version has: a setting that could not be read is not written either.
        static DefenderPrefs TargetFor(DefenderPrefs had)
        {
            var low = DefenderPrefs.LowImpact;
            return new DefenderPrefs
            {
                ScanAvgCpuLoadFactor = had.ScanAvgCpuLoadFactor == null ? null : low.ScanAvgCpuLoadFactor,
                ScanOnlyIfIdleEnabled = had.ScanOnlyIfIdleEnabled == null ? null : low.ScanOnlyIfIdleEnabled,
                DisableCpuThrottleOnIdleScans = had.DisableCpuThrottleOnIdleScans == null ? null : low.DisableCpuThrottleOnIdleScans,
                RandomizeScheduleTaskTimes = had.RandomizeScheduleTaskTimes == null ? null : low.RandomizeScheduleTaskTimes,
                DisableCatchupQuickScan = had.DisableCatchupQuickScan == null ? null : low.DisableCatchupQuickScan,
                DisableCatchupFullScan = had.DisableCatchupFullScan == null ? null : low.DisableCatchupFullScan,
            };
        }

        static List<string> Differences(DefenderPrefs want, DefenderPrefs got)
        {
            string Bad(string n, object w, object g) => w == null || Equals(w, g) ? null : n + " (pedido " + w + ", quedó " + (g?.ToString() ?? "sin valor") + ")";
            return new[]
            {
                Bad("ScanAvgCPULoadFactor", want.ScanAvgCpuLoadFactor, got?.ScanAvgCpuLoadFactor),
                Bad("ScanOnlyIfIdleEnabled", want.ScanOnlyIfIdleEnabled, got?.ScanOnlyIfIdleEnabled),
                Bad("DisableCpuThrottleOnIdleScans", want.DisableCpuThrottleOnIdleScans, got?.DisableCpuThrottleOnIdleScans),
                Bad("RandomizeScheduleTaskTimes", want.RandomizeScheduleTaskTimes, got?.RandomizeScheduleTaskTimes),
                Bad("DisableCatchupQuickScan", want.DisableCatchupQuickScan, got?.DisableCatchupQuickScan),
                Bad("DisableCatchupFullScan", want.DisableCatchupFullScan, got?.DisableCatchupFullScan),
            }.Where(x => x != null).ToList();
        }

        void Verify(DefenderPrefs target)
        {
            var problems = Differences(target, Dfn.ReadPrefs());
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

        void Store(State s) { if (s.Prefs == null && s.AddedExclusions.Count == 0) Forget(); else Save(s); }

        public void Forget() { if (File.Exists(file)) File.Delete(file); }

        static int? ParseInt(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : (int?)null;
        static bool? ParseBool(string s) => bool.TryParse(s, out var v) ? v : (bool?)null;
    }
}
