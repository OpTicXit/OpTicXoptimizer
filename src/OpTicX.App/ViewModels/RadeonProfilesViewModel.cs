using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    /// <summary>The Radeon driver's own settings: three ready-made mixes and each setting on its own, only the ones this card has.</summary>
    public class RadeonProfilesViewModel : ToolPageViewModel
    {
        public const string CardId = "amd-software-info";
        const string Drivers = "https://www.amd.com/en/support/download/drivers.html";
        readonly CliContext ctx;
        readonly Action<string> open;
        string mode = RadeonProfiles.Modes[0];
        RadeonState state;
        IReadOnlyList<string> refused = new string[0];

        public RadeonProfilesViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open)
            : base(Page.RadeonProfiles, "Optimize", loc, runner, confirm) { this.ctx = ctx; this.open = open; }

        RadeonStore Store => ctx.Radeon;

        public override IReadOnlyList<ToolAction> Actions
        {
            get
            {
                if (state == null) return new[] { Act("Tool.Refresh", Load), Act("Rad.Download", () => open?.Invoke(Drivers)) };
                var l = new List<ToolAction> { Act("Rad.Apply", Apply, true), Act("Tool.Refresh", Load), Act("Rad.Shaders", ClearShaders) };
                if (Store.Mode != null) l.Add(Act("Rad.Undo", Undo));
                return l;
            }
        }

        protected override void Load() => Run(T("Tool.Loading"), () =>
        {
            state = null;
            if (Store?.Available != true) return;
            state = Store.Read();
            if (!string.IsNullOrEmpty(Store.Mode)) mode = Store.Mode;
        }, () => Raise(nameof(Actions)));

        protected override IEnumerable<ToolRow> Build()
        {
            if (state == null) { yield return new ToolRow { Id = "none", Title = T("Rad.NoDriver"), Note = T("Rad.NoDriver.Note") }; yield break; }
            var on = Store.Mode;
            yield return new ToolRow
            {
                Id = "card", Title = string.IsNullOrWhiteSpace(state.Name) ? "AMD Radeon" : state.Name, Note = T("Rad.Card", state.Values.Count),
                State = on == null ? T("Nip.None") : on == "" ? T("Rad.Own") : T(Store.Changed > 0 ? "Rad.Changed" : "Rad.Using", T("Nip.Mode." + on)),
                StateKind = on == null ? ToolState.None : Store.Changed > 0 ? ToolState.Warn : ToolState.Good,
                Warning = refused.Count > 0 ? T("Rad.Refused", string.Join(", ", refused.Select(r => T("Rad.S." + r)))) : "",
            };
            var pick = new ToolRow { Id = "mode", Title = T("Nip.Pick.mode"), Note = T("Rad.Mode." + mode), Options = RadeonProfiles.Modes.Select(m => new ToolOption { Id = m, Label = T("Nip.Mode." + m) }).ToList() };
            pick.Option = pick.Options.First(o => o.Id == mode);
            pick.Picked = v => { mode = v; Message = ""; Render(); };
            yield return pick;
            yield return new ToolRow { IsHeader = true, Title = T("Rad.Each") };
            foreach (var name in RadeonProfiles.Names)
            {
                if (!state.Values.TryGetValue(name, out var now)) continue;
                var row = new ToolRow { Id = name, Title = T("Rad.S." + name), Note = T("Rad.N." + name) };
                var all = RadeonProfiles.Choices(name, state).ToList();
                if (!all.Contains(now)) all.Add(now);
                row.Options = all.Select(v => new ToolOption { Id = v.ToString(), Label = Label(name, v) }).ToList();
                row.Option = row.Options.First(o => o.Id == now.ToString());
                row.Picked = v => Set(name, int.Parse(v));
                yield return row;
            }
        }

        string Label(string name, int v)
        {
            if (name == "vsync") return T("Rad.V.vsync." + Math.Min(3, Math.Max(0, v)));
            if (name == "tess") return v == 0 ? T("Rad.V.tess.amd") : v == 1 ? T("Rad.V.tess.game") : v == RadeonDriver.TessLevel + 1 ? T("Rad.V.off") : T("Rad.V.tess.max", v - RadeonDriver.TessLevel);
            if (v == 0) return T("Rad.V.off");
            return name == "limit" ? T("Rad.V.fps", v) : name == "aniso" ? v + "x" : T("Rad.V.on");
        }

        void Apply()
        {
            if (!Ask(T("Rad.Confirm", T("Nip.Mode." + mode)) + "\n\n" + T("Rad.Mode." + mode))) return;
            Work(mode, ActivityKind.Apply, () => refused = Store.Apply(mode), "Rad.Done");
        }

        void Set(string name, int value) => Work(name + "=" + value, ActivityKind.Apply, () => refused = Store.Set(name, value) ? new string[0] : new[] { name }, "Rad.Set");

        void Undo() => Work("undo", ActivityKind.Revert, () => { Store.Undo(); Store.Forget(); refused = new string[0]; }, "Rad.Undone");

        void ClearShaders() => Run(T("Tool.Working"), Store.ClearShaders, () => Message = T("Rad.Shaders.Done"));

        void Work(string detail, ActivityKind kind, Action work, string done) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { work(); ok = true; }
            finally { ctx.Activity?.Append(kind, "AMD Radeon", ok, detail); state = Store.Read(); } // also after a failure: the page shows what is really set
        }, () => { Message = refused.Count > 0 ? "" : T(done); Raise(nameof(Actions)); });
    }
}
