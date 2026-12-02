using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace OpTicX.Engine.Overclock.Macm
{
    public class MappedMacmView : IMacmView
    {
        readonly MemoryMappedFile _file;
        readonly MemoryMappedViewAccessor _view;

        MappedMacmView(MemoryMappedFile file, MemoryMappedViewAccessor view) { _file = file; _view = view; }

        // null when the block does not exist (Afterburner closed).
        public static MappedMacmView TryOpen()
        {
            MemoryMappedFile f;
            try { f = MemoryMappedFile.OpenExisting(MacmLayout.MapName, MemoryMappedFileRights.ReadWrite); }
            catch (FileNotFoundException) { return null; }
            try { return new MappedMacmView(f, f.CreateViewAccessor()); }
            catch { f.Dispose(); throw; }
        }

        public int Length => (int)Math.Min(_view.Capacity, int.MaxValue);
        public int ReadInt32(int offset) => _view.ReadInt32(offset);
        public void WriteInt32(int offset, int value) => _view.Write(offset, value);

        public string ReadAnsi(int offset, int max)
        {
            var n = Math.Max(0, Math.Min(max, Length - offset));
            var b = new byte[n];
            _view.ReadArray(offset, b, 0, n);
            var len = Array.IndexOf(b, (byte)0);
            return Encoding.Default.GetString(b, 0, len < 0 ? n : len);
        }

        public void Dispose() { _view.Dispose(); _file.Dispose(); }
    }
}
