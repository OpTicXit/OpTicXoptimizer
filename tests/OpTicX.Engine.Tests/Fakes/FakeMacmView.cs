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
