using System;

namespace OpTicX.Engine.Drivers
{
    public static class DriverVersionBlob
    {
        // Layout: bytes 8-23 class GUID, 24-31 FILETIME (UTC), 32-39 packed version.
        public static bool TryParse(byte[] data, out Guid classGuid, out DateTime? date, out Version version)
        {
            classGuid = Guid.Empty; date = null; version = null;
            if (data == null || data.Length < 40) return false;
            var g = new byte[16];
            Array.Copy(data, 8, g, 0, 16);
            classGuid = new Guid(g);
            long ft = BitConverter.ToInt64(data, 24);
            if (ft > 0)
            {
                try { date = DateTime.FromFileTimeUtc(ft); } catch (ArgumentOutOfRangeException) { }
            }
            ulong v = BitConverter.ToUInt64(data, 32);
            version = new Version((int)((v >> 48) & 0xFFFF), (int)((v >> 32) & 0xFFFF),
                                  (int)((v >> 16) & 0xFFFF), (int)(v & 0xFFFF));
            return true;
        }
    }
}
