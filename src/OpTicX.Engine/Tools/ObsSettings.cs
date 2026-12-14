using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;

namespace OpTicX.Engine.Tools
{
    /// <summary>One value of an OBS profile's basic.ini. The rest of the file stays byte for byte.</summary>
    public class ObsSettingChange : IChange
    {
        public const string KeyPrefix = "obs:";
        readonly string file, section, name;
        readonly Func<bool> running;

        public ObsSettingChange(string profilesDir, string profile, string section, string name, string applied, Func<bool> running)
        {
            // The folder name comes from a file any program can write: it must stay inside the profiles folder.
            if (string.IsNullOrWhiteSpace(profile) || profile.Trim('.') == "" || profile.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("profile");
            file = Path.Combine(profilesDir, profile, "basic.ini");
            this.section = section; this.name = name; this.running = running; AppliedValue = applied;
            Key = KeyPrefix + profile + "|" + section + "|" + name;
        }

        public static ObsSettingChange FromKey(string key, string profilesDir, Func<bool> running)
        {
            var p = key.StartsWith(KeyPrefix, StringComparison.Ordinal) ? key.Substring(KeyPrefix.Length).Split('|') : new string[0];
            return p.Length == 3 ? new ObsSettingChange(profilesDir, p[0], p[1], p[2], Values.Absent, running) : null;
        }

        public string Key { get; }
        public Scope Scope => Scope.User;
        public string AppliedValue { get; }
        public string DefaultValue => Values.Absent; // OBS fills in its own
        public bool TargetExists() => File.Exists(file);

        public string ReadCurrent()
        {
            var lines = File.ReadAllLines(file);
            return Find(lines, out _, out var at) ? lines[at].Substring(lines[at].IndexOf('=') + 1).Trim() : Values.Absent;
        }

        // False = the value is not there; insert = where it would go, or -1 when the section is missing too.
        bool Find(IReadOnlyList<string> lines, out int insert, out int at)
        {
            insert = -1; at = -1;
            var inside = false;
            for (var i = 0; i < lines.Count; i++)
            {
                var l = lines[i].Trim();
                if (l.StartsWith("[", StringComparison.Ordinal)) { if (inside) return false; inside = l == "[" + section + "]"; if (inside) insert = i + 1; continue; }
                if (!inside || l.Length == 0) continue;
                insert = i + 1;
                var eq = l.IndexOf('=');
                if (eq > 0 && l.Substring(0, eq).Trim() == name) { at = i; return true; }
            }
            return false;
        }

        public void Write(string value)
        {
            // OBS keeps its settings in memory and writes them over the file when it closes.
            if (running?.Invoke() == true) throw new InvalidOperationException("OBS is open");
            var text = File.ReadAllText(file);
            var eol = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = text.Split(new[] { eol }, StringSplitOptions.None).ToList();
            var found = Find(lines, out var insert, out var at);
            if (value == Values.Absent) { if (!found) return; lines.RemoveAt(at); }
            else if (found) lines[at] = name + "=" + value;
            else if (insert >= 0) lines.Insert(insert, name + "=" + value);
            else lines.AddRange(new[] { "[" + section + "]", name + "=" + value, "" });

            // Whole or not at all, and the previous file stays next to it.
            var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var w = new StreamWriter(new FileStream(temp, FileMode.CreateNew), new UTF8Encoding(true))) w.Write(string.Join(eol, lines));
                File.Replace(temp, file, file + ".opticx.bak");
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    /// <summary>A lighter choice inside OBS, for the profile in use.</summary>
    public class ObsOption
    {
        public string Id;
        public bool On;
        public bool CanUndo;
        public IReadOnlyList<ObsSettingChange> Changes;
    }

    public class ObsSettings
    {
        // In OBS' own log: the encoders this version offers on this PC, and what Simple mode calls them.
        static readonly KeyValuePair<string, string>[] Hardware = { new KeyValuePair<string, string>("obs_nvenc_h264_tex", "nvenc"), new KeyValuePair<string, string>("h264_texture_amf", "amd"), new KeyValuePair<string, string>("obs_qsv11_v2", "qsv") };

        readonly string root;
        readonly Func<bool> running;
        public ObsSettings(string root, Func<bool> running) { this.root = root; this.running = running; }
        public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio");
        string ProfilesDir => Path.Combine(root, "basic", "profiles");

        public bool Open => running?.Invoke() == true;

        /// <summary>Folder of the profile in use; null when there is none to read.</summary>
        public string Profile()
        {
            foreach (var f in new[] { "user.ini", "global.ini" }) // OBS 31 moved it from the second to the first
            {
                var file = Path.Combine(root, f);
                if (!File.Exists(file)) continue;
                var name = File.ReadAllLines(file).SkipWhile(l => l.Trim() != "[Basic]").Skip(1).TakeWhile(l => !l.StartsWith("[", StringComparison.Ordinal)).FirstOrDefault(l => l.StartsWith("ProfileDir=", StringComparison.Ordinal))?.Substring(11).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                try { return Change(name, "Output", "Mode", "").TargetExists() ? name : null; } catch (ArgumentException) { return null; }
            }
            return null;
        }

        ObsSettingChange Change(string profile, string section, string name, string value) => new ObsSettingChange(ProfilesDir, profile, section, name, value, running);

        /// <summary>Only what makes sense for this profile. Encoder and preset need Simple mode: in Advanced they live in files that differ per encoder.</summary>
        public IReadOnlyList<ObsOption> List(TweakEngine engine, IEnumerable<string> encoders, out bool advanced)
        {
            advanced = false;
            var list = new List<ObsOption>();
            var p = Profile();
            if (p == null) return list;
            string Get(string section, string name) => Change(p, section, name, "").ReadCurrent();
            void Add(string id, bool on, bool offer, params ObsSettingChange[] changes)
            {
                var undo = changes.Any(c => engine.TryGetSaved(c, out _));
                if (on || offer) list.Add(new ObsOption { Id = id, On = on, CanUndo = on && undo, Changes = changes });
            }

            advanced = Get("Output", "Mode") == "Advanced";
            if (!advanced)
            {
                bool Cpu(string v) => v.StartsWith("x264", StringComparison.Ordinal);
                string stream = Get("SimpleOutput", "StreamEncoder"), record = Get("SimpleOutput", "RecEncoder");
                var hw = Hardware.Where(h => encoders.Contains(h.Key)).Select(h => h.Value).FirstOrDefault();
                var cpu = Cpu(stream) || Cpu(record);
                ObsSettingChange s = Change(p, "SimpleOutput", "StreamEncoder", hw), r = Change(p, "SimpleOutput", "RecEncoder", hw);
                // On: both, so undoing finds whichever was changed. Off: only the ones the processor does.
                Add("encoder", !cpu && stream != Values.Absent, hw != null, !cpu ? new[] { s, r } : new[] { Cpu(stream) ? s : null, Cpu(record) ? r : null }.Where(c => c != null).ToArray());
                var preset = Get("SimpleOutput", "NVENCPreset2");
                if (stream.StartsWith("nvenc", StringComparison.Ordinal)) Add("preset", new[] { "p1", "p2", "p3", "p4" }.Contains(preset), true, Change(p, "SimpleOutput", "NVENCPreset2", "p4"));
            }
            Add("bitrate", Get("Output", "DynamicBitrate") == "true", true, Change(p, "Output", "DynamicBitrate", "true"));
            // Without resizing the filter does nothing.
            if (Get("Video", "BaseCX") != Get("Video", "OutputCX")) Add("scale", Get("Video", "ScaleType") == "bilinear", true, Change(p, "Video", "ScaleType", "bilinear"));
            return list;
        }

        /// <summary>Values saved from any profile, for "Revert all".</summary>
        public void RevertAll(TweakEngine engine, Action<string, Exception> failed)
        {
            foreach (var key in engine.SavedKeys(Scope.User, ObsSettingChange.KeyPrefix))
                try
                {
                    var c = ObsSettingChange.FromKey(key, ProfilesDir, running);
                    if (c != null && c.TargetExists()) engine.RevertValue(c, "revert-all"); // a deleted profile has nothing to put back
                }
                catch (Exception e) { failed(key, e); }
        }
    }
}
