using System.Globalization;
using System.IO;
using System;

namespace OpTicX.Engine.Engine
{
    public class FileLog
    {
        private readonly string _path;
        private readonly Action<string> _ensureDir;
        private static readonly object _oneAtATime = new object();

        // ensureDir: prepares the log folder (null = Directory.CreateDirectory).
        public FileLog(string path, Action<string> ensureDir = null)
        { _path = path; _ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        // One line per entry: CR/LF inside the message (e.g. from tool output) become spaces.
        public void Write(string line)
        {
            _ensureDir(Path.GetDirectoryName(_path));
            var text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + line.Replace('\r', ' ').Replace('\n', ' ') + Environment.NewLine;
            // The window, a page at work and the playbook's own process may write at once. The change is already made by the time it is logged:
            // a file that stays busy loses the line, it does not turn a change that worked into a failed one.
            lock (_oneAtATime)
                for (var i = 0; ; i++)
                    try { File.AppendAllText(_path, text); return; }
                    catch (IOException) { if (i == 5) return; System.Threading.Thread.Sleep(20); }
        }
    }
}
