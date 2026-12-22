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
            card = last ?? mine ?? card; series = card.Series;
            if (last != null && NvidiaProfiles.Modes.Contains(Store.Mode)) mode = Store.Mode;
        }, () => Raise(nameof(Actions)));

        string Name(NvidiaCard c) => c.Model + (c.Laptop ? " " + T("Nip.Laptop") : "");
        string FileName => "OpTicX " + Name(card) + " - " + T("Nip.Mode." + mode) + ".nip";

        protected override IEnumerable<ToolRow> Build()
        {
            var using_ = NvidiaProfiles.Cards.FirstOrDefault(c => c.Id == Store?.CardId);
            yield return new ToolRow
            {
                Id = "mine", Title = mine != null ? Name(mine) : found.Length > 0 ? found : T("Nip.NoCard"),
                Note = mine != null ? T("Nip.Mine") : T("Nip.Unlisted"),
                State = !Applied ? T("Nip.None") : T(Store.Changed > 0 ? "Nip.Changed" : "Nip.Using", using_ == null ? "" : Name(using_), T("Nip.Mode." + Store.Mode)),
                StateKind = !Applied ? ToolState.None : Store.Changed > 0 ? ToolState.Warn : ToolState.Good,
                Warning = refused.Count > 0 ? T("Nip.Refused", refused.Count) : "",
            };
            yield return new ToolRow { IsHeader = true, Title = T("Nip.Choose") };
            yield return Choice("series", NvidiaProfiles.Series.Select(s => new ToolOption { Id = s, Label = T("Nip.Series." + (s == "mx" ? "mx" : int.Parse(s) >= 20 && s.Length == 2 ? "rtx" : "gtx"), s) }), series, v => { series = v; card = mine?.Series == v ? mine : First(v); });
            yield return Choice("card", NvidiaProfiles.Cards.Where(c => c.Series == series).Select(c => new ToolOption { Id = c.Id, Label = Name(c) }), card.Id, v => card = NvidiaProfiles.Cards.Single(c => c.Id == v),
                mine != null && card != mine ? T("Nip.NotMine", Name(mine)) : "");
            yield return Choice("mode", NvidiaProfiles.Modes.Select(m => new ToolOption { Id = m, Label = T("Nip.Mode." + m) }), mode, v => mode = v, "", T("Nip.Mode." + mode + ".Note"));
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

        void SaveOnly() => Run(T("Tool.Loading"), () => SaveFile(), () => Message = T("Nip.Saved", Path.Combine(folder, FileName)));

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
                try { SaveFile(); refused = Store.Apply(card, mode); ok = true; }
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
