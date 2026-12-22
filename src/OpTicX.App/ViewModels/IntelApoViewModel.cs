using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;

namespace OpTicX.App.ViewModels
{
    /// <summary>The steps that turn Intel APO on, in order: what this PC already has and a button for what is missing.
    /// Intel gives no way to switch it from outside its app, so the last step happens there.</summary>
    public class IntelApoViewModel : ToolPageViewModel
    {
        public const string CardId = "intel-apo-info", BinaryId = "intel-bot-info";
        const string Package = "https://www.intel.com/content/www/us/en/download/869519/intel-platform-performance-package.html";
        const string App = "https://www.intel.com/content/www/us/en/download/870620/intel-application-optimization-user-interface.html";
        const string Help = "https://www.intel.com/content/www/us/en/support/articles/000095419/processors.html";

        readonly CliContext ctx;
        readonly Action<string> open;
        ApoState state;
        FirmwareInfo firmware;

        public IntelApoViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open)
            : base(Page.IntelApo, "Hardware", loc, runner, confirm) { this.ctx = ctx; this.open = open; }

        /// <summary>Whether Intel lists this processor for a card: the page and its buttons only exist when it does.</summary>
        public static CpuFit Fit(CliContext ctx, string id = CardId) => CpuFits.Of(ctx?.Catalog?.Tweaks.FirstOrDefault(t => t.Id == id)?.Cpu, ctx?.System);
        public static bool Offers(CliContext ctx) => Fit(ctx) == CpuFit.Yes || Fit(ctx) == CpuFit.Limited;

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Tool.Refresh", Load), Act("Apo.Intel", () => open?.Invoke(Help)) };

        protected override void Load() => Run(T("Apo.Reading"), () =>
        {
            state = (ctx.Apo ?? new WindowsApoSource(ctx.Commands)).Read();
            firmware = firmware ?? ctx.Firmware?.Read();
        });

        protected override IEnumerable<ToolRow> Build()
        {
            if (state == null) yield break;
            var full = Fit(ctx) == CpuFit.Yes;
            yield return new ToolRow
            {
                Id = "cpu", Title = CpuFits.Short(ctx.System.CpuName), StateKind = full ? ToolState.Good : ToolState.Warn, State = T(full ? "Apo.Cpu.Yes" : "Apo.Cpu.Limited"),
                Note = T(full ? "Apo.Cpu.Yes.Note" : "Apo.Cpu.Limited.Note"),
                Warning = !full && state.FastCores > 0 && state.FastCores < 6 ? T("Apo.Cpu.Few", state.FastCores) : "",
            };
            yield return new ToolRow { IsHeader = true, Title = T("Apo.Steps") };

            // The BIOS option itself cannot be read: the devices it brings can.
            yield return new ToolRow
            {
                Id = "bios", Title = T("Apo.Bios"), StateKind = state.Dtt ? ToolState.Good : ToolState.None, State = T(state.Dtt ? "Apo.Found" : state.Framework ? "Apo.Unsure" : "Apo.NotFound"),
                Note = T(state.Dtt ? "Apo.Bios.On" : state.Framework ? "Apo.Bios.Framework" : "Apo.Bios.Off"),
                Actions = !state.Dtt && firmware?.Uefi == true ? new[] { Act("Bios.Reboot", Reboot, !state.Framework) } : new ToolAction[0],
            };

            var maker = string.IsNullOrWhiteSpace(firmware?.BoardMaker) ? "" : " (" + firmware.BoardMaker.Trim() + ")";
            yield return new ToolRow
            {
                Id = "driver", Title = T("Apo.Driver"), StateKind = state.DttReady ? ToolState.Good : state.Dtt ? ToolState.Warn : ToolState.None,
                State = T(state.DttReady ? "Apo.Installed" : state.DttOld ? "Apo.Old" : state.Dtt ? "Apo.Unsure" : "Apo.NotFound"),
                Detail = state.DttVersion == null ? "" : T("Apo.Version", state.DttVersion),
                Note = state.DttReady ? T("Apo.Driver.Ready") : full ? T("Apo.Driver.Package") : T("Apo.Driver.Maker", maker),
                Actions = state.DttReady ? new ToolAction[0]
                    : full ? new[] { Act("Apo.OpenDownload", () => open?.Invoke(Package), true) }
                    : new[] { Act("Featured.OpenUpdate", () => open?.Invoke("ms-settings:windowsupdate"), true) },
            };

            var app = state.AppId != null;
            var launch = Act("Apo.OpenApp", Launch, true);
            yield return new ToolRow
            {
                Id = "app", Title = "3. Intel Application Optimization", StateKind = app ? ToolState.Good : ToolState.None, State = T(app ? "Apo.Installed" : "Apo.NotFound"),
                Note = T(app ? "Apo.App.On" : full ? "Apo.App.Package" : "Apo.App.Get"),
                Actions = app ? new ToolAction[0] : new[] { Act("Apo.OpenDownload", () => open?.Invoke(App), state.DttReady) },
            };
            yield return new ToolRow
            {
                Id = "on", Title = T("Apo.On"), State = T("Apo.InApp"), Note = T(full ? "Apo.On.Note" : "Apo.On.Limited"),
                Actions = app ? new[] { launch } : new ToolAction[0],
            };
            if (Fit(ctx, BinaryId) == CpuFit.Yes)
                yield return new ToolRow { Id = "binary", Title = "Intel Binary Optimization Tool", State = T("Apo.InApp"), Note = T("Apo.Binary.Note"), Actions = app ? new[] { launch } : new ToolAction[0] };
        }

        // By its Start menu entry, through Explorer: it opens as the user, not as administrator.
        void Launch()
        {
            try { ctx.Commands.Run("explorer.exe", "\"shell:AppsFolder\\" + state.AppId + "\""); } // Explorer answers 1 even when it works
            catch (Exception e) { Message = T("Tool.Failed", e.Message); }
        }

        void Reboot()
        {
            if (!Ask(T("Bios.Reboot.Confirm"))) return;
            try
            {
                var r = ctx.Commands.Run("shutdown.exe", "/r /fw /t 5");
                if (r.ExitCode != 0) Message = T("Bios.Reboot.Failed") + " " + r.Output;
            }
            catch (Exception e) { Message = T("Bios.Reboot.Failed") + " " + e.Message; }
        }
    }
}
