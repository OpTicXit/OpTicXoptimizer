using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Overclock
{
    public struct FanPoint { public int Temp, Percent; public FanPoint(int temp, int percent) { Temp = temp; Percent = percent; } }

    /// <summary>
    /// The user's fan curve, followed while OpTicX is open: Afterburner's shared memory only takes a fixed speed.
    /// Anything unusual (no temperature, an error, OpTicX closing) gives the fan back to the card.
    /// </summary>
    public class GpuFanCurve
    {
        public const int FullAt = 85, MinTemp = 20, MaxTemp = 100;
        const int Drop = 3, Step = 3, MaxBlind = 3; // °C it must cool down before slowing, smallest change in %, reads without temperature
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly FanPoint[] Factory = { new FanPoint(40, 30), new FanPoint(60, 45), new FanPoint(75, 70), new FanPoint(85, 100) };

        readonly object gate = new object();
        readonly MacmClient macm;
        readonly Func<int, double?> temp; // by Afterburner's index of the card
        readonly string file;
        readonly Action<string> log, ensureDir;
        int blind, set = -1, reached;
        bool unsaved;

        public GpuFanCurve(MacmClient macm, Func<int, double?> temp, string file, Action<string> log, Action<string> ensureDir)
        { this.macm = macm; this.temp = temp; this.file = file; this.log = log ?? (_ => { }); this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); Load(); }

        /// <summary>The card whose fan follows the curve; null = off.</summary>
        public string GpuId { get; private set; }
        public IReadOnlyList<FanPoint> Points { get; private set; } = Factory;
        public bool Running => GpuId != null;
        /// <summary>Called once, before the fan is first held: starts what gives it back if the app is ended by force (--fan-guard).</summary>
        public Action Guard { get; set; }
        /// <summary>Stopped on its own because the temperature could not be read or the fan could not be set.</summary>
        public bool Failed { get; private set; }

        public static FanPoint[] Clean(IEnumerable<FanPoint> p)
        {
            var l = p.OrderBy(x => x.Temp).Select(x => new FanPoint(Math.Max(MinTemp, Math.Min(MaxTemp, x.Temp)), Math.Max(0, Math.Min(100, x.Percent)))).ToArray();
            for (var i = 1; i < l.Length; i++) l[i].Percent = Math.Max(l[i].Percent, l[i - 1].Percent); // hotter is never slower
            return l;
        }

        /// <summary>Straight lines between the points. From 85 °C the fan always goes at full speed.</summary>
        public static int Speed(IReadOnlyList<FanPoint> p, double t)
        {
            if (t >= FullAt) return 100;
            if (t <= p[0].Temp) return p[0].Percent;
            for (var i = 1; i < p.Count; i++)
                if (t <= p[i].Temp) return p[i].Temp == p[i - 1].Temp ? p[i].Percent : (int)Math.Round(p[i - 1].Percent + (p[i].Percent - p[i - 1].Percent) * (t - p[i - 1].Temp) / (p[i].Temp - p[i - 1].Temp));
            return p[p.Count - 1].Percent;
        }

        /// <summary>Called for every pixel a point is dragged, so the next Tick (or Pause) writes it to the disk.</summary>
        public void SetPoints(IEnumerable<FanPoint> p) { lock (gate) { Points = Clean(p); set = -1; unsaved = true; } }

        public bool Start(string gpuId)
        {
            lock (gate) { GpuId = gpuId; Failed = false; blind = 0; set = -1; reached = 0; Save(); }
            Tick();
            return Running;
        }

        /// <summary>Every few seconds while the app is open.</summary>
        public void Tick()
        {
            lock (gate)
            {
                if (unsaved) Save();
                if (GpuId == null) return;
                var s = macm.Read();
                var g = s.State == MacmState.Ready ? s.Gpus.FirstOrDefault(x => x.GpuId == GpuId) : null;
                if (g == null || !g.Fan.Available) { set = -1; return; } // Afterburner closed: it is not holding the fan; goes on when it is back
                var t = temp(g.Index);
                if (t == null || t < 5 || t > 125) { if (++blind >= MaxBlind) GiveUp("no temperature"); return; }
                blind = 0;
                // Slows down only after cooling a few degrees, so it does not go up and down all the time.
                if (t > reached || t < reached - Drop) reached = (int)Math.Round(t.Value);
                var want = Math.Max(g.Fan.Min, Math.Min(g.Fan.Max, Speed(Points, reached)));
                if (set >= 0 && !g.FanAuto && Math.Abs(want - set) < Step && !(want == 100 && set != 100)) return;
                var guard = Guard; Guard = null;
                try { guard?.Invoke(); } catch (Exception e) { log("fan curve | no guard | " + e.Message); }
                var r = macm.Apply(g.Index, new GpuSettings { Fan = want }, TimeSpan.FromSeconds(3), g.GpuId, true);
                if (r == MacmApplyResult.Applied) set = want;
                else if (r != MacmApplyResult.Busy && ++blind >= MaxBlind) GiveUp(r.ToString());
            }
        }

        void GiveUp(string why) { log("fan curve | stopped | " + why); Stop(); Failed = true; }

        /// <summary>The fan goes back to the card, and the curve stays off.</summary>
        public void Stop() { lock (gate) { var id = GpuId; GpuId = null; set = -1; Save(); Auto(id); } }

        /// <summary>OpTicX is closing: the fan goes back to the card, and the curve goes on the next time.</summary>
        public void Pause() { lock (gate) { if (unsaved) Save(); Auto(GpuId); set = -1; } }

        void Auto(string id)
        {
            if (id == null) return;
            var s = macm.Read();
            var g = s.State == MacmState.Ready ? s.Gpus.FirstOrDefault(x => x.GpuId == id) : null;
            if (g == null || !g.Fan.Available || g.FanAuto) return;
            for (var i = 0; i < 3; i++) if (macm.Apply(g.Index, new GpuSettings { Fan = GpuSettings.AutoFan }, TimeSpan.FromSeconds(3), id) != MacmApplyResult.Busy) return;
        }

        void Load()
        {
            try
            {
                if (!File.Exists(file)) return;
                var l = File.ReadAllLines(file);
                var p = l.Skip(1).Select(x => x.Split('\t')).Where(x => x.Length == 2).Select(x => new FanPoint(int.Parse(x[0], Inv), int.Parse(x[1], Inv))).ToList();
                if (p.Count == Factory.Length) { Points = Clean(p); GpuId = l[0].Length > 0 ? l[0] : null; }
            }
            catch (Exception e) { log("fan curve | file not read | " + e.Message); }
        }

        void Save()
        {
            unsaved = false;
            try { ensureDir(Path.GetDirectoryName(file)); SafeFile.WriteLines(file, new[] { GpuId ?? "" }.Concat(Points.Select(p => p.Temp.ToString(Inv) + "\t" + p.Percent.ToString(Inv)))); }
            catch (Exception e) { log("fan curve | file not saved | " + e.Message); }
        }
    }
}
