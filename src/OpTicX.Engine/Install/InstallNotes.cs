using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Install
{
    public class InstallNotesText
    {
        public LocalizedText FileName { get; set; }
        public LocalizedText Title { get; set; }
        public LocalizedText ProfileLabel { get; set; }
        public LocalizedText DateLabel { get; set; }
        public LocalizedText WindowsLabel { get; set; }
        public LocalizedText UnknownProfile { get; set; }
        // Section titles.
        public LocalizedText Applied { get; set; }
        public LocalizedText AppsRemoved { get; set; }
        public LocalizedText OtherActive { get; set; }
        public LocalizedText Skipped { get; set; }
        public LocalizedText Boot { get; set; }
        public LocalizedText Undo { get; set; }
        public LocalizedText Reboot { get; set; }
        // Skip reasons.
        public LocalizedText NotCompatible { get; set; }
        public LocalizedText Tamper { get; set; }
        public LocalizedText NotApplied { get; set; }
        public LocalizedText Partial { get; set; }
        public LocalizedText Error { get; set; }
        public LocalizedText MenuOk { get; set; }
        public LocalizedText MenuFixed { get; set; }
        public LocalizedText MenuFailed { get; set; }
        public LocalizedText RecoveryOk { get; set; }
        public LocalizedText RecoveryFailed { get; set; }
        public LocalizedText UndoText { get; set; }
        public LocalizedText BeforeOpticxText { get; set; }
        public LocalizedText RebootText { get; set; }
        public LocalizedText Wallpaper { get; set; }
        public LocalizedText WallpaperApplied { get; set; }
        public LocalizedText WallpaperDeclined { get; set; }
        public LocalizedText WallpaperKept { get; set; }
        public LocalizedText WallpaperMissing { get; set; }
        public LocalizedText WallpaperFailed { get; set; }
        public Dictionary<string, LocalizedText> Profiles { get; set; } = new Dictionary<string, LocalizedText>();
        public Dictionary<string, LocalizedText> Categories { get; set; } = new Dictionary<string, LocalizedText>();

        public static InstallNotesText Load(string file)
        {
            try
            {
                return new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                    .Deserialize<InstallNotesText>(File.ReadAllText(file));
            }
            catch (Exception e) { throw new InvalidDataException("Invalid install notes file " + file + ": " + e.Message, e); }
        }
    }

    // What the welcome panel shows: the real counts from the same detection the notes use.
    // NotApplied: in the profile but off after the install (box unticked in the playbook, or the apply failed: the notes list each one).
    public class InstallSummary { public int Applied, NotApplied, Skipped, Errors; }

    public static class InstallNotes
    {
        static string T(LocalizedText t, string lang) => t == null ? "" : (lang == "en" ? t.En : t.Es) ?? "";

        static bool IsAppx(TweakDefinition t) => t.Changes != null && t.Changes.Any(c => c.Appx != null);

        public static string Render(Catalog.Catalog catalog, TweakEngine engine, SystemInfo sys, string profile, string lang,
                                    BootGuardResult boot, DateTime now, InstallNotesText text, string wallpaper = null, InstallSummary summary = null)
        {
            lang = lang == "en" ? "en" : "es";
            var known = !string.IsNullOrEmpty(profile);
            var states = new List<KeyValuePair<TweakDefinition, TweakState>>();
            var errors = new Dictionary<TweakDefinition, string>();
            foreach (var t in catalog.Tweaks.Where(t => t.Type == "toggle"))
            {
                try { states.Add(new KeyValuePair<TweakDefinition, TweakState>(t, engine.Detect(t))); }
                catch (Exception e) { errors[t] = e.Message; }
            }
            bool InProfile(TweakDefinition t) => known && t.Profiles != null && t.Profiles.Contains(profile);
            bool On(TweakState s) => s == TweakState.Applied || s == TweakState.Partial;
            string Name(TweakDefinition t) => T(t.Name, lang);

            var sb = new StringBuilder();
            void Line(string s = "") => sb.Append(s).Append("\r\n");
            void Section(string title) { Line(); Line(title); Line(new string('-', title.Length)); }

            Line(T(text.Title, lang));
            Line(new string('=', Math.Max(1, T(text.Title, lang).Length)));
            string profileName = !known ? T(text.UnknownProfile, lang)
                : text.Profiles != null && text.Profiles.TryGetValue(profile, out var pl) ? T(pl, lang) : profile;
            Line(T(text.ProfileLabel, lang) + ": " + profileName);
            Line(T(text.DateLabel, lang) + ": " + now.ToString("yyyy-MM-dd HH:mm"));
            Line(T(text.WindowsLabel, lang) + ": " + sys.Build);

            var applied = states.Where(p => On(p.Value) && !IsAppx(p.Key)).ToList();
            var inProfile = applied.Where(p => InProfile(p.Key)).ToList();
            if (inProfile.Count > 0)
            {
                Section(T(text.Applied, lang));
                var cats = (text.Categories ?? new Dictionary<string, LocalizedText>()).Keys.ToList();
                cats.AddRange(inProfile.Select(p => p.Key.Category).Where(c => c != null && !cats.Contains(c)).Distinct());
                foreach (var cat in cats)
                {
                    var items = inProfile.Where(p => p.Key.Category == cat).ToList();
                    if (items.Count == 0) continue;
                    Line();
                    Line(text.Categories != null && text.Categories.TryGetValue(cat, out var ct) ? T(ct, lang) : cat);
                    foreach (var p in items)
                    {
                        Line("* " + Name(p.Key) + (p.Value == TweakState.Partial ? " (" + T(text.Partial, lang) + ")" : ""));
                        Line("  " + T(p.Key.Does, lang));
                        Line("  " + T(p.Key.Tradeoff, lang));
                    }
                }
            }

            var apps = states.Where(p => On(p.Value) && IsAppx(p.Key) && InProfile(p.Key)).ToList();
            if (apps.Count > 0)
            {
                Section(T(text.AppsRemoved, lang));
                foreach (var p in apps) Line("* " + Name(p.Key) + (p.Value == TweakState.Partial ? " (" + T(text.Partial, lang) + ")" : ""));
            }

            var other = applied.Where(p => !InProfile(p.Key)).ToList();
            if (other.Count > 0)
            {
                Section(T(text.OtherActive, lang));
                foreach (var p in other) Line("* " + Name(p.Key));
            }

            var skipped = new List<string>();
            foreach (var p in states.Where(p => !On(p.Value) && InProfile(p.Key)))
            {
                string reason = p.Value == TweakState.NotApplied ? T(text.NotApplied, lang)
                    : p.Key.Conditions != null && p.Key.Conditions.Contains("tamper-off") && sys.TamperProtectionOn ? T(text.Tamper, lang)
                    : T(text.NotCompatible, lang);
                skipped.Add("* " + Name(p.Key) + ": " + reason);
            }
            foreach (var kv in errors.Where(kv => InProfile(kv.Key)))
                skipped.Add("* " + Name(kv.Key) + ": " + T(text.Error, lang) + " (" + kv.Value + ")");
            if (skipped.Count > 0)
            {
                Section(T(text.Skipped, lang));
                foreach (var s in skipped) Line(s);
            }

            if (summary != null)
            {
                summary.Applied = inProfile.Count + apps.Count;
                summary.Errors = errors.Count(kv => InProfile(kv.Key));
                summary.NotApplied = states.Count(p => !On(p.Value) && InProfile(p.Key) && p.Value == TweakState.NotApplied);
                summary.Skipped = skipped.Count - summary.Errors - summary.NotApplied;
            }

            // wallpaper: applied | declined | kept | missing | failed (null: not part of this run).
            if (wallpaper != null)
            {
                Section(T(text.Wallpaper, lang));
                Line(T(wallpaper == "applied" ? text.WallpaperApplied : wallpaper == "declined" ? text.WallpaperDeclined
                    : wallpaper == "kept" ? text.WallpaperKept : wallpaper == "missing" ? text.WallpaperMissing : text.WallpaperFailed, lang));
            }

            if (boot != null)
            {
                Section(T(text.Boot, lang));
                Line(T(boot.Menu == BootOutcome.Ok ? text.MenuOk : boot.Menu == BootOutcome.Fixed ? text.MenuFixed : text.MenuFailed, lang));
                Line(T(boot.Recovery == BootOutcome.Failed ? text.RecoveryFailed : text.RecoveryOk, lang));
                if (!string.IsNullOrEmpty(boot.Detail)) Line(boot.Detail);
            }

            Section(T(text.Undo, lang));
            Line(T(text.UndoText, lang));
            Line(T(text.BeforeOpticxText, lang));
            Section(T(text.Reboot, lang));
            Line(T(text.RebootText, lang));
            return sb.ToString();
        }

        // Writes the notes for lang (UTF-8 with BOM) and deletes the other language's file.
        public static string Write(string desktopDir, string lang, string content, InstallNotesText text)
        {
            var mine = lang == "en" ? "en" : "es";
            var other = mine == "en" ? "es" : "en";
            var otherFile = Path.Combine(desktopDir, T(text.FileName, other));
            try { if (File.Exists(otherFile)) File.Delete(otherFile); } catch { } // best effort: the notes must still be written
            var path = Path.Combine(desktopDir, T(text.FileName, mine));
            File.WriteAllText(path, content, new UTF8Encoding(true));
            return path;
        }
    }
}
