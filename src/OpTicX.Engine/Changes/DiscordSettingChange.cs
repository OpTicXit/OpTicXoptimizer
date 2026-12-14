using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Changes
{
    // Hardware acceleration in Discord's settings.json. Only that word changes; the rest of the file stays as it is.
    public class DiscordSettingChange : IChange
    {
        public const string Open = "Discord is open";
        static readonly Regex Value = new Regex("(\"enableHardwareAcceleration\"\\s*:\\s*)(true|false)", RegexOptions.CultureInvariant);
        readonly string _file;
        readonly Func<bool> _running;

        public DiscordSettingChange(string file, Func<bool> running) { _file = file; _running = running; }

        public static string DefaultFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "discord", "settings.json"); } }

        public string Key { get { return "discord:enableHardwareAcceleration"; } }
        public Scope Scope { get { return Scope.User; } }
        public string AppliedValue { get { return "false"; } }
        public string DefaultValue { get { return Values.Absent; } } // Discord's own: on
        public bool TargetExists() { return _file != null && File.Exists(_file); }
        public string ReadCurrent() { var m = Value.Match(File.ReadAllText(_file)); return m.Success ? m.Groups[2].Value : Values.Absent; }

        public void Write(string value)
        {
            // Discord keeps its settings in memory and writes them over the file.
            if (_running?.Invoke() == true) throw new InvalidOperationException(Open);
            if (value != "true" && value != "false" && value != Values.Absent) throw new ArgumentException("bad Discord value " + value);
            var text = File.ReadAllText(_file);
            var word = value == Values.Absent ? "true" : value; // absent means on, so the key can stay
            var brace = text.IndexOf('{');
            if (brace < 0) throw new InvalidOperationException("unknown Discord settings file");
            if (Value.IsMatch(text)) text = Value.Replace(text, m => m.Groups[1].Value + word, 1);
            else if (value == Values.Absent) return;
            else text = text.Insert(brace + 1, "\"enableHardwareAcceleration\": " + word + (text.Substring(brace + 1).TrimStart().StartsWith("}", StringComparison.Ordinal) ? "" : ","));
            // Whole or not at all, and the previous file stays next to it.
            var temp = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var w = new StreamWriter(new FileStream(temp, FileMode.CreateNew), new UTF8Encoding(false))) w.Write(text);
                File.Replace(temp, _file, _file + ".opticx.bak");
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
