using System.Globalization;
using System.IO;
using System;

namespace OpTicX.Engine.Engine
{
    public class FileLog
    {
        private readonly string _path;
        private readonly Action<string> _ensureDir;

        // ensureDir: prepares the log folder (null = Directory.CreateDirectory).
        public FileLog(string path, Action<string> ensureDir = null)
        { _path = path; _ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        public void Write(string line)
        {
            _ensureDir(Path.GetDirectoryName(_path));
            File.AppendAllText(_path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + line + Environment.NewLine);
        }
    }
}
