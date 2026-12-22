using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;

namespace OpTicX.App.ViewModels
{
    /// <summary>What an AMD Ryzen processor needs to give its best: checks what is in place, and on two-block X3D models chooses the core block for games.</summary>
    public class RyzenViewModel : ToolPageViewModel
    {
        const string Drivers = "https://www.amd.com/en/support/download/drivers.html", Master = "https://www.amd.com/en/products/software/ryzen-master.html";
        readonly CliContext ctx;
        readonly Action<string> open;
        readonly Action<Page> go;
        readonly Func<string> pick;
        RyzenState state;
        string general = "auto";
        IReadOnlyList<KeyValuePair<string, string>> games = new KeyValuePair<string, string>[0];

        public RyzenViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open, Action<Page> go, Func<string> pick)
            : base(Page.Ryzen, "Hardware", loc, runner, confirm) { this.ctx = ctx; this.open = open; this.go = go; this.pick = pick; }

        public static bool Offers(CliContext ctx) => RyzenState.Is(ctx?.System?.CpuName);
        bool Two => RyzenState.TwoBlocks(ctx.System?.CpuName);
        bool CanChoose => Two && state?.CacheDriver == true;

        public override IReadOnlyList<ToolAction> Actions => CanChoose ? new[] { Act("GameGpu.Add", Add, true), Act("Tool.Refresh", Load) } : new[] { Act("Tool.Refresh", Load) };

        protected override void Load() => Run(T("Tool.Loading"), Read, () => Raise(nameof(Actions)));
        void Read()
        {
            state = RyzenState.Read(ctx.Registry);
            if (!CanChoose) return;
            general = VCache.Get(ctx.Engine, ctx.Registry); games = VCache.Games(ctx.Engine, ctx.Registry);
        }

        protected override IEnumerable<ToolRow> Build()
        {
            if (state == null) yield break;
            yield return new ToolRow { Id = "cpu", Title = CpuFits.Short(ctx.System.CpuName), Note = T(Two ? "Ryz.Cpu.Two" : (ctx.System.CpuName ?? "").IndexOf("X3D", StringComparison.OrdinalIgnoreCase) >= 0 ? "Ryz.Cpu.X3D" : "Ryz.Cpu") };
            yield return new ToolRow { IsHeader = true, Title = T("Ryz.Check") };
            yield return Check("chipset", state.Chipset != null, string.IsNullOrEmpty(state.Chipset) ? "" : T("Apo.Version", state.Chipset), "Apo.Installed", Act("Apo.OpenDownload", () => open?.Invoke(Drivers), true));
            if (Two)
            {
                yield return Check("cache", state.CacheDriver, "", "Apo.Installed", Act("Apo.OpenDownload", () => open?.Invoke(Drivers), true));
                yield return Check("gamebar", state.GameBar && state.GameMode, "", "Ryz.Ready", Act("Ryz.OpenGameMode", () => open?.Invoke("ms-settings:gaming-gamemode")));
                yield return Check("balanced", state.Balanced, "", "Ryz.Ready", Act("Ryz.OpenPower", () => go?.Invoke(Page.Power)));
            }
            else yield return new ToolRow { Id = "power", Title = T("Ryz.power"), Note = T("Ryz.power.Note"), Actions = new[] { Act("Ryz.OpenPower", () => go?.Invoke(Page.Power)) } };
            if (CanChoose)
            {
                yield return new ToolRow { IsHeader = true, Title = T("Ryz.Block") };
                var row = new ToolRow { Id = "general", Title = T("Ryz.General"), Note = T("Ryz.General.Note"), Options = new[] { "auto", "1" }.Select(Option).ToList() };
                row.Option = row.Options.FirstOrDefault(o => o.Id == general);
                row.Picked = v => { if (v != "1" || Ask(T("Ryz.Confirm"))) Work("general", v == "auto", v, () => VCache.Set(ctx.Engine, ctx.Registry, v)); else Render(); };
                yield return row;
                if (games.Count == 0) yield return new ToolRow { Id = "nogames", Title = T("Ryz.NoGames"), Note = T("Ryz.NoGames.Note") };
                foreach (var g in games)
                {
                    var r = new ToolRow { Id = g.Key, Title = Path.GetFileNameWithoutExtension(g.Key), Detail = g.Key, Options = new[] { "1", "0" }.Select(Option).ToList() };
                    r.Option = r.Options.FirstOrDefault(o => o.Id == g.Value);
                    r.Picked = v => Work(g.Key, false, v, () => VCache.SetGame(ctx.Engine, ctx.Registry, g.Key, v));
                    r.Actions = new[] { Act("GameGpu.Remove", () => Work(g.Key, true, "", () => VCache.RemoveGame(ctx.Engine, ctx.Registry, g.Key))) };
                    yield return r;
                }
            }
            yield return new ToolRow { IsHeader = true, Title = T("Ryz.More") };
            yield return new ToolRow { Id = "bios", Title = T("Ryz.bios"), Note = T("Ryz.bios.Note"), Actions = new[] { Act("Ryz.OpenBios", () => go?.Invoke(Page.Bios)) } };
            yield return new ToolRow { Id = "master", Title = "Ryzen Master, PBO, Curve Optimizer", Note = T("Ryz.master.Note"), Actions = new[] { Act("Ryz.OpenMaster", () => open?.Invoke(Master)) } };
        }

        ToolOption Option(string id) => new ToolOption { Id = id, Label = T("Ryz.Choice." + id) };
        ToolRow Check(string id, bool ok, string detail, string good, ToolAction fix) => new ToolRow
        {
            Id = id, Title = T("Ryz." + id), Detail = detail, Note = T("Ryz." + id + (ok ? ".Yes" : ".No")), StateKind = ok ? ToolState.Good : ToolState.Warn,
            State = T(ok ? good : "Ryz.Look"), Actions = ok ? new ToolAction[0] : new[] { fix },
        };

        void Add()
        {
            var exe = pick?.Invoke();
            if (exe != null) Work(Path.GetFileName(exe), false, "1", () => VCache.SetGame(ctx.Engine, ctx.Registry, exe, "1"));
        }

        void Work(string target, bool back, string detail, Action work) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { work(); ok = true; }
            finally { ctx.Activity?.Append(back ? ActivityKind.Revert : ActivityKind.Apply, "V-Cache " + target, ok, detail); Read(); }
        }, () => Message = T("Ryz.Done"));
    }
}
