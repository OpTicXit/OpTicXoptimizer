using System;
using System.Text;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Tests.Fakes
{
    // Afterburner's control block as a byte[]. Entry fields: field i of entry e is at HeaderSize + e*EntrySize + 4*i.
    public class FakeMacmView : IMacmView
    {
        public byte[] Data;
        public bool Disposed;
        public Action<int, int> AfterWrite; // test hook: (offset, value) after each write
        public int HeaderSize = 36, EntrySize = 3760;

        public FakeMacmView(int length) { Data = new byte[length]; }

        // One valid GPU: version 2.3, flags boost/power/thermal, CoreBoost -200000..300000 def 0 cur 0.
        public static FakeMacmView Valid(int version = 0x00020003, int entries = 1)
        {
            var v = new FakeMacmView(36 + entries * 3760);
            v.SetHeader(0, MacmLayout.Signature);
            v.SetHeader(4, version);
            v.SetHeader(8, 36);
            v.SetHeader(12, entries);
            v.SetHeader(16, 3760);
            for (var e = 0; e < entries; e++)
            {
                v.SetEntry(e, 0, 0x800 | 0x1000 | 0x400 | 0x2000);
                Control(v, e, 47, 0, -200000, 300000, 0);
                Control(v, e, 51, 0, -500000, 1000000, 0);
                Control(v, e, 43, 100, 50, 120, 100);
                Control(v, e, 55, 83, 65, 90, 83);
                v.SetAnsi(e, 3500, "VEN_10DE&DEV_25A2");
            }
            return v;
        }

        // GPU 0 without boost controls: plain CoreClock (fields 1-4) and MemoryClock (9-12).
        public static FakeMacmView PlainClocks()
        {
            var v = Valid();
            v.SetEntry(0, 0, 0x1 | 0x4);
            Control(v, 0, 1, 1500000, 300000, 2000000, 1400000);
            Control(v, 0, 9, 7000000, 400000, 8000000, 6800000);
            return v;
        }

        /// <summary>A desktop card with everything: the real curve of an RTX 3050 (127 points), voltage and a fan on automatic. Behaves like Afterburner on a flush.</summary>
        /// <summary>As the real Afterburner: applying leaves the MHz of the points as they were until it is told to read the curve again.
        /// mhzMove: whether they then carry the offsets (what its SDK says) or stay at the factory ones.</summary>
        public static FakeMacmView WithCurve(bool takesCurve = true, bool mhzMove = true)
        {
            var v = Valid();
            v.SetEntry(0, 0, 0x800 | 0x1000 | 0x400 | 0x2000 | 0x8 | 0x80 | MacmLayout.FlagCurve);
            Control(v, 0, 47, 0, -1000000, 1000000, 0); Control(v, 0, 31, 0, 0, 100, 0);
            v.SetEntry(0, MacmLayout.FanSpeed, 34); v.SetEntry(0, MacmLayout.FanFlags, 1); v.SetEntry(0, MacmLayout.FanMin, 30); v.SetEntry(0, MacmLayout.FanMax, 100);
            int[] mv = { 450, 650, 700, 750, 800, 850, 900, 950, 1000, 1050, 1100, 1150, 1238 }, mhz = { 210, 1100, 1237, 1402, 1537, 1642, 1740, 1815, 1882, 1935, 1972, 1987, 1995 };
            var factory = new int[127]; v.SetEntry(0, MacmLayout.CurveCount, 127);
            for (var i = 0; i < 127; i++)
            {
                var at = 450 + i * 6.25; var k = 1; while (at > mv[k]) k++;
                factory[i] = (int)Math.Round((mhz[k - 1] + (mhz[k] - mhz[k - 1]) * (at - mv[k - 1]) / (mv[k] - mv[k - 1])) / 7.5) * 7500;
                v.SetEntry(0, MacmLayout.CurvePoints + 3 * i, 450000 + i * 6250); v.SetEntry(0, MacmLayout.CurvePoints + 3 * i + 1, factory[i]);
            }
            v.AfterWrite = (o, val) =>
            {
                if (o != MacmLayout.OffCommand || val == 0) return;
                if (val == MacmLayout.FlushCommand && !takesCurve) for (var i = 0; i < 127; i++) v.SetEntry(0, MacmLayout.CurvePoints + 3 * i + 2, 0);
                if (val == MacmLayout.RefreshCurveCommand)
                {
                    var on = (v.GetEntry(0, 0) & MacmLayout.FlagCurveOn) != 0;
                    for (var i = 0; i < 127; i++)
                    {
                        var f = MacmLayout.CurvePoints + 3 * i;
                        v.SetEntry(0, f + 1, factory[i] + (on && mhzMove ? v.GetEntry(0, f + 2) : 0));
                    }
                }
                v.SetHeader(MacmLayout.OffCommand, 0);
            };
            return v;
        }

        static void Control(FakeMacmView v, int e, int first, int cur, int min, int max, int def)
        {
            v.SetEntry(e, first, cur); v.SetEntry(e, first + 1, min); v.SetEntry(e, first + 2, max); v.SetEntry(e, first + 3, def);
        }

        public void SetHeader(int offset, int value) => BitConverter.GetBytes(value).CopyTo(Data, offset);
        public void SetEntry(int entry, int field, int value) => SetHeader(HeaderSize + entry * EntrySize + 4 * field, value);
        public int GetEntry(int entry, int field) => ReadInt32(HeaderSize + entry * EntrySize + 4 * field);
        public void SetAnsi(int entry, int offset, string s) => Encoding.ASCII.GetBytes(s).CopyTo(Data, HeaderSize + entry * EntrySize + offset);

        public int Length => Data.Length;
        public int ReadInt32(int offset) => BitConverter.ToInt32(Data, offset);
        public void WriteInt32(int offset, int value) { SetHeader(offset, value); AfterWrite?.Invoke(offset, value); }

        public string ReadAnsi(int offset, int max)
        {
            var n = Math.Min(max, Data.Length - offset);
            var end = Array.IndexOf(Data, (byte)0, offset, n);
            return Encoding.ASCII.GetString(Data, offset, (end < 0 ? offset + n : end) - offset);
        }

        public void Dispose() { Disposed = true; }
    }
}
