using System.Globalization;
using System.IO;
using System;

namespace OpTicX.Engine.Engine
{
    public class FileLog
    {
        private readonly string _path;
        public FileLog(string path) { _path = path; }

        public void Write(string line)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.AppendAllText(_path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + line + Environment.NewLine);
        }
    }
}
