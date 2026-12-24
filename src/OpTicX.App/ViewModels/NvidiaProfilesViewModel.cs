using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;

namespace OpTicX.App.ViewModels
{
    /// <summary>Pick a series, a card and what matters most: one button saves the .nip file and puts it in the driver.</summary>
    public class NvidiaProfilesViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly string folder;
        readonly Action<string> open;
        string series = NvidiaProfiles.Series[0], mode = "performance", found = "";
        NvidiaCard card, mine;
        IReadOnlyList<string> refused = new string[0];
        class Found { public string Path; public NvidiaCard Card; public string Mode; }
        IReadOnlyList<Found> files = new Found[0];
        Found inDriver; // a profile the driver has although OpTicX did not put it there

        /// <summary>folder: where the files are saved.</summary>
        public NvidiaProfilesViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open, string folder)
            : base(Page.NvidiaProfiles, "Optimize", loc, runner, confirm) { this.ctx = ctx; this.open = open; this.folder = folder; card = First(series); }

        static NvidiaCard First(string s) => NvidiaProfiles.Cards.First(c => c.Series == s);
        NvidiaProfileStore Store => ctx.NvidiaProfile;
        bool Applied => Store?.CardId != null;

        public override IReadOnlyList<ToolAction> Actions
        {
            get
            {
                var l = new List<ToolAction> { Act("Nip.Apply", Apply, true), Act("Nip.Save", SaveOnly), Act("Nip.Folder", OpenFolder) };
                if (Applied) l.Add(Act("Nip.Undo", Undo));
                return l;
            }
        }

        protected override void Load() => Run(T("Tool.Loading"), () =>
        {
            var gpu = ctx.Gpus?.Invoke().FirstOrDefault(g => g.Vendor == "nvidia");
            found = gpu?.Name ?? ""; mine = NvidiaProfiles.Find(gpu?.Name, ctx.System?.IsLaptop ?? false);
            Store?.Read();
            var last = NvidiaProfiles.Cards.FirstOrDefault(c => c.Id == Store?.CardId);
            files = FindFiles(); inDriver = null;
            if (last == null && Store?.Available == true)
            {
                var mineToo = mine == null ? new Found[0] : NvidiaProfiles.Modes.Select(m => new Found { Card = mine, Mode = m });
                inDriver = files.Concat(mineToo).FirstOrDefault(f => Store.Has(f.Card, f.Mode));
                if (inDriver != null) { last = inDriver.Card; mode = inDriver.Mode; }
            }
            card = last ?? mine ?? card; series = card.Series;
            if (last != null && Store?.Mode != null && NvidiaProfiles.Modes.Contains(Store.Mode)) mode = Store.Mode;
        }, () => Raise(nameof(Actions)));

        string Name(NvidiaCard c) => c.Model + (c.Laptop ? " " + T("Nip.Laptop") : "");
        string FileName => NameOf(card, mode);
        string NameOf(NvidiaCard c, string m) => "OpTicX " + Name(c) + " - " + T("Nip.Mode." + m) + ".nip";

        /// <summary>The OpTicX profiles in the folder, told by what they hold: the name changes with the language. Cards that share the settings are told by the name.</summary>
        IReadOnlyList<Found> FindFiles()
        {
            var l = new List<Found>();
            try
            {
                if (!Directory.Exists(folder)) return l;
                var all = NvidiaProfiles.Cards.SelectMany(c => NvidiaProfiles.Modes.Select(m => new Found { Card = c, Mode = m })).ToList();
                var byContent = all.ToLookup(f => Signature(NvidiaProfiles.Settings(f.Card, f.Mode).Select(s => new KeyValuePair<string, string>(OpTicX.Engine.Changes.NvidiaSettingChange.Ids[s.Key].ToString(), s.Value.ToString()))));
                foreach (var path in Directory.GetFiles(folder, "*.nip").OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase).Take(50))
                {
                    var name = Path.GetFileName(path);
                    Found f = null;
                    try
                    {
                        var same = byContent[Signature(Read(path).Descendants("ProfileSetting").Select(s => new KeyValuePair<string, string>((string)s.Element("SettingID"), (string)s.Element("SettingValue"))))].ToList();
                        f = same.FirstOrDefault(x => NameOf(x.Card, x.Mode) == name) ?? same.FirstOrDefault(x => x.Card == mine && name.Contains(x.Card.Model + " "))
                            ?? same.OrderByDescending(x => x.Card.Model.Length).FirstOrDefault(x => name.Contains(x.Card.Model + " ")) ?? same.FirstOrDefault(x => x.Card == mine) ?? same.FirstOrDefault();
                    }
                    catch (Exception e) when (e is System.Xml.XmlException || e is IOException || e is UnauthorizedAccessException) { continue; } // broken, or in use by another program: the others still count
                    f = f ?? all.FirstOrDefault(x => NameOf(x.Card, x.Mode) == name); // saved by an earlier version, with other settings
                    if (f != null) l.Add(new Found { Path = path, Card = f.Card, Mode = f.Mode });
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { ctx.Log?.Invoke("error | nip | " + e.Message); }
            return l;
        }
        // Anyone may have written these files and the app runs as administrator: no DTD, nothing read from elsewhere, and a size limit.
        static System.Xml.Linq.XDocument Read(string path)
        {
            var safe = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000 };
            using (var s = File.OpenRead(path)) using (var x = System.Xml.XmlReader.Create(s, safe)) return System.Xml.Linq.XDocument.Load(x);
        }
        static string Signature(IEnumerable<KeyValuePair<string, string>> s) => string.Join(";", s.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value));

        bool InUse(NvidiaCard c, string m) => Applied ? Store.CardId == c.Id && Store.Mode == m : inDriver != null && inDriver.Card == c && inDriver.Mode == m;

        protected override IEnumerable<ToolRow> Build()
        {
            var using_ = NvidiaProfiles.Cards.FirstOrDefault(c => c.Id == Store?.CardId);
            yield return new ToolRow
            {
                Id = "mine", Title = mine != null ? Name(mine) : found.Length > 0 ? found : T("Nip.NoCard"),
                Note = (mine != null ? T("Nip.Mine") : T("Nip.Unlisted")) + (Applied && Store.Yours > 0 ? "\n" + T(Store.Yours == 1 ? "Nip.YoursOne" : "Nip.Yours", Store.Yours) : ""),
                State = !Applied ? inDriver == null ? T("Nip.None") : T("Nip.Using", Name(inDriver.Card), T("Nip.Mode." + inDriver.Mode)) : T(Store.Changed > 0 ? "Nip.Changed" : "Nip.Using", using_ == null ? "" : Name(using_), T("Nip.Mode." + Store.Mode)),
                StateKind = !Applied ? inDriver == null ? ToolState.None : ToolState.Good : Store.Changed > 0 ? ToolState.Warn : ToolState.Good,
                Warning = refused.Count > 0 ? T("Nip.Refused", refused.Count) : "",
            };
            if (files.Count > 0) yield return new ToolRow { IsHeader = true, Title = T("Nip.Files") };
            foreach (var f in files)
            {
                var on = InUse(f.Card, f.Mode);
                yield return new ToolRow
                {
                    Id = "file:" + Path.GetFileName(f.Path), Title = Path.GetFileNameWithoutExtension(f.Path), Note = T("Nip.Mode." + f.Mode + ".Note"),
                    State = T(on ? "Nip.FileOn" : "Nip.FileHere"), StateKind = on ? ToolState.Good : ToolState.None,
                    Warning = mine != null && f.Card != mine ? T("Nip.NotMine", Name(mine)) : "",
                    Actions = on ? new ToolAction[0] : new[] { Act("Nip.ApplyThis", () => { card = f.Card; series = card.Series; mode = f.Mode; refused = new string[0]; Render(); Apply(); }) },
                };
            }
            yield return new ToolRow { IsHeader = true, Title = T("Nip.Choose") };
            yield return Choice("series", NvidiaProfiles.Series.Select(s => new ToolOption { Id = s, Label = T("Nip.Series." + (s == "mx" ? "mx" : int.Parse(s) >= 20 && s.Length == 2 ? "rtx" : "gtx"), s) }), series, v => { series = v; card = mine?.Series == v ? mine : First(v); });
            yield return Choice("card", NvidiaProfiles.Cards.Where(c => c.Series == series).Select(c => new ToolOption { Id = c.Id, Label = Name(c) }), card.Id, v => card = NvidiaProfiles.Cards.Single(c => c.Id == v),
                mine != null && card != mine ? T("Nip.NotMine", Name(mine)) : "");
            yield return Choice("mode", NvidiaProfiles.Modes.Select(m => new ToolOption { Id = m, Label = T("Nip.Mode." + m) + (InUse(card, m) ? " · " + T("Nip.FileOn") : files.Any(f => f.Card == card && f.Mode == m) ? " · " + T("Nip.FileHere") : "") }), mode, v => mode = v, "", T("Nip.Mode." + mode + ".Note"));
            yield return new ToolRow { IsHeader = true, Title = T("Nip.What") };
            yield return new ToolRow { Id = "what", Title = FileName, Note = string.Join("\n", Lines(card, mode).Select(k => "• " + T("Nip.L." + k))), Warning = mode == "performance" && card.Laptop ? T("Nip.Heat") : "" };
        }

        ToolRow Choice(string id, IEnumerable<ToolOption> options, string now, Action<string> set, string warning = "", string note = null)
        {
            var row = new ToolRow { Id = id, Title = T("Nip.Pick." + id), Note = note ?? T("Nip.Pick." + id + ".Note"), Warning = warning, Options = options.ToList() };
            row.Option = row.Options.FirstOrDefault(o => o.Id == now);
            row.Picked = v => { set(v); refused = new string[0]; Message = ""; Render(); };
            return row;
        }

        /// <summary>What a profile does, in words: the text keys, read from the settings themselves.</summary>
        public static IEnumerable<string> Lines(NvidiaCard card, string mode)
        {
            var s = NvidiaProfiles.Settings(card, mode).ToDictionary(x => x.Key, x => x.Value);
            uint V(string k) => s.TryGetValue(k, out var v) ? v : 0;
            yield return V("PREFERRED_PSTATE") == 1 ? "power" : "powerAuto";
            yield return V("PRERENDERLIMIT") == 1 ? "queue1" : "queue0";
            yield return V("VSYNCMODE") == 0x08416747 ? "vsyncOff" : "vsyncGame";
            yield return "free";
            yield return V("QUALITY_ENHANCEMENTS") == 20 ? "texFast" : V("QUALITY_ENHANCEMENTS") == 10 ? "texMid" : V("ANISO_MODE_LEVEL") == 16 ? "tex16" : "tex8";
            if (V("AO_MODE") > 0) yield return "shade";
            if (V("AA_MODE_REPLAY") > 0) yield return V("AA_MODE_REPLAY") == 0x24 ? "aa4" : "aa2";
            if (V("MAXWELL_B_SAMPLE_INTERLEAVE") == 1) yield return "mfaa";
            if (card.Rtx) yield return V("NGX_DLSS_SR_OVERRIDE_RENDER_PRESET_SELECTION") == 13 ? "dlssM" : "dlssK";
            if (card.Rtx && V("NGX_DLSS_SR_MODE") == 0) yield return "dlssFast";
            if (V("NGX_DLSS_RR_OVERRIDE") == 1) yield return "rays";
            if (V("NGX_DLSS_FG_OVERRIDE") == 1) yield return V("NGX_DLSSG_MULTI_FRAME_COUNT") == 3 ? "frames4" : "frames";
            yield return "cache";
        }

        string SaveFile() { Directory.CreateDirectory(folder); var f = Path.Combine(folder, FileName); File.WriteAllBytes(f, NvidiaProfiles.Nip(card, mode)); return f; }

        void SaveOnly() => Run(T("Tool.Loading"), () => { SaveFile(); files = FindFiles(); }, () => Message = T("Nip.Saved", Path.Combine(folder, FileName)));

        void OpenFolder()
        {
            try { Directory.CreateDirectory(folder); open?.Invoke(folder); } catch (Exception e) { Message = T("Tool.Failed", e.Message); }
        }

        void Apply()
        {
            if (Store == null || !Store.Available) { Message = T("Nip.NoDriver"); return; }
            var text = T("Nip.Confirm", Name(card), T("Nip.Mode." + mode)) + (mine != null && card != mine ? "\n\n" + T("Nip.NotMine", Name(mine)) : "") + (mode == "performance" && card.Laptop ? "\n\n" + T("Nip.Heat") : "");
            if (!Ask(text)) return;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { SaveFile(); files = FindFiles(); refused = Store.Apply(card, mode); inDriver = null; ok = true; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, "NVIDIA " + card.Model, ok, mode); }
            }, () => { Message = T("Nip.Done", Path.Combine(folder, FileName)); Raise(nameof(Actions)); changed?.Invoke(); });
        }

        void Undo() => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { Store.Undo(); Store.Forget(); refused = new string[0]; ok = true; }
            finally { ctx.Activity?.Append(ActivityKind.Revert, "NVIDIA", ok, "profile"); }
        }, () => { Message = T("Nip.Undone"); Raise(nameof(Actions)); changed?.Invoke(); });

        internal Action changed; // the catalog shows some of the same settings
    }
}
