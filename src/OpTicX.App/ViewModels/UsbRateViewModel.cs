using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tools;

namespace OpTicX.App.ViewModels
{
    /// <summary>USB Hz: how often Windows asks each mouse, pad and keyboard, with the driver OpTicX fetches from its author.</summary>
    public class UsbRateViewModel : ToolPageViewModel
    {
        public const string DriverPage = "https://github.com/LordOfMice/hidusbf";
        readonly CliContext ctx;
        readonly Action<string> open;
        readonly Func<string> pickZip;
        readonly Action goMouse, catalogChanged;
        readonly Func<Task> wait;
        IReadOnlyList<RateDevice> devices = new RateDevice[0];
        IReadOnlyList<RateBuild> available = new RateBuild[0];
        readonly Dictionary<string, int> set = new Dictionary<string, int>();
        readonly HashSet<string> changed = new HashSet<string>();
        RateBuild? installed;
        bool integrity, foreign;

        // The last change, until the user keeps it: without an answer it goes back, in case the mouse is what stopped.
        class Trial { public RateDevice Device; public int Before; public bool WasOurs; }
        Trial trial;

        // wait: how long a change has to be kept; replaced by tests.
        public UsbRateViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open, Func<string> pickZip, Action goMouse, Action catalogChanged, Func<Task> wait = null)
            : base(Page.UsbRate, "Hardware", loc, runner, confirm)
        { this.ctx = ctx; this.open = open; this.pickZip = pickZip; this.goMouse = goMouse; this.catalogChanged = catalogChanged; this.wait = wait ?? (() => Task.Delay(TimeSpan.FromSeconds(20))); }

        public Task Waiting { get; private set; } = Task.FromResult(0);

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Tool.Refresh", Load), Act("UsbRate.Measure", () => goMouse?.Invoke()), Act("Interrupts.UndoAll", UndoAll) };
        protected override void Load() { if (ctx.UsbRates == null) { Render(); return; } Run(T("Tool.Working"), Read); }

        void Read()
        {
            var u = ctx.UsbRates;
            devices = u.Devices(); available = u.Available(); installed = u.Installed(); integrity = u.IntegrityOn; foreign = u.Foreign;
            set.Clear(); changed.Clear();
            foreach (var d in devices) { set[d.Instance] = u.CurrentHz(d); if (u.Changed(ctx.Engine, d.Instance)) changed.Add(d.Instance); }
        }

        protected override IEnumerable<ToolRow> Build()
        {
            if (ctx.UsbRates == null) { yield return new ToolRow { Title = T("UsbRate.NotHere") }; yield break; }
            if (trial != null)
                yield return new ToolRow { Id = "trial", Title = T("UsbRate.Trial", trial.Device.Name), Note = T("UsbRate.Trial.Note"), State = T("UsbRate.Trial.State"), StateKind = ToolState.Warn,
                    Actions = new[] { Act("UsbRate.Keep", Keep, true), Act("UsbRate.Back", () => Back(trial)) } };
            yield return new ToolRow { IsHeader = true, Title = T("UsbRate.Driver") };
            var have = available.Count > 0 || installed != null;
            yield return new ToolRow
            {
                Id = "driver", Title = "hidusbf (SweetLow)", StateKind = foreign ? ToolState.Warn : have ? ToolState.Good : ToolState.None,
                State = T(foreign ? "UsbRate.Driver.Foreign" : installed != null ? "UsbRate.Driver.On" : have ? "UsbRate.Driver.Ready" : "UsbRate.Driver.Missing"),
                Note = T(foreign ? "UsbRate.Driver.Foreign.Note" : have ? "UsbRate.Driver.Have" : "UsbRate.Driver.Get"),
                Detail = installed != null ? T("UsbRate.Build." + installed) : "",
                Warning = integrity ? T("UsbRate.Integrity") : "",
                Actions = new[] { Act(have ? "UsbRate.DownloadAgain" : "UsbRate.Download", Download, !have), Act("UsbRate.Pick", Pick), Act("UsbRate.Page", () => open?.Invoke(DriverPage)) },
            };
            yield return new ToolRow { IsHeader = true, Title = T("UsbRate.Devices") };
            if (devices.Count == 0) yield return new ToolRow { Id = "none", Title = T("UsbRate.None") };
            foreach (var d in devices) yield return Row(d);
        }

        static string Hz(int hz) => hz + " Hz";

        ToolRow Row(RateDevice d)
        {
            var native = UsbRates.NativeHz(d); var now = set.TryGetValue(d.Instance, out var s) ? s : 0;
            var row = new ToolRow
            {
                Id = d.Instance, Title = d.Name, Detail = T("UsbRate.Kind." + d.Kind) + " · " + T("UsbRate.Speed." + (d.Speed >= 1 && d.Speed <= 3 ? d.Speed : 0)),
                State = now > 0 ? Hz(now) : native > 0 ? Hz(native) : "—", StateKind = now > 0 ? ToolState.Good : ToolState.None,
                Note = T(now > 0 ? (d.Kind == "mouse" ? "UsbRate.Note.Set" : "UsbRate.Note.SetOther") : d.Speed < 1 || d.Speed > 3 ? "UsbRate.Note.Unknown" : native >= 1000 ? "UsbRate.Note.Fast" : "UsbRate.Note.Slow", native),
            };
            var usable = UsbRates.Options(d).Where(o => installed == o.Build || (available.Contains(o.Build) && (o.Build == RateBuild.NoPatch || !integrity))).ToList();
            if (!foreign && trial == null && usable.Count > 0)
            {
                var options = usable.Select(o => new ToolOption { Id = o.Hz.ToString(), Label = Hz(o.Hz) + (o.Build == RateBuild.NoPatch ? "" : " " + T("UsbRate.Patches")) }).ToList();
                options.Insert(0, new ToolOption { Id = "0", Label = native > 0 ? T("UsbRate.Own", native) : T("UsbRate.Own.Unknown") });
                if (options.All(o => o.Id != now.ToString())) options.Add(new ToolOption { Id = now.ToString(), Label = Hz(now) });
                row.Options = options; row.Option = options.First(o => o.Id == now.ToString());
                row.Picked = v => { var hz = int.Parse(v); if (hz == 0) Undo(d); else Change(d, hz, now); };
            }
            if (changed.Contains(d.Instance) && trial == null) row.Actions = new[] { Act("Services.Undo", () => Undo(d)) };
            return row;
        }

        string Explain(Exception e) => e is UsbRateException u ? T("UsbRate.Error." + u.Reason, devices.FirstOrDefault(d => d.Instance == u.Device)?.Name ?? u.Device, e.Message) : T("Tool.Failed", e.Message);

        // One change at a time: the result is read again even when it failed.
        void Work(string busy, Action work, Action<bool> done)
        {
            Exception error = null;
            Run(busy, () =>
            {
                try { work(); }
                catch (Exception e) { error = e; ctx.Log?.Invoke("error | usb-rate | " + e.Message); }
                Read();
            }, () => { Message = error != null ? Explain(error) : T(ctx.UsbRates.NeedsReboot ? "UsbRate.Reboot" : "UsbRate.Done"); done?.Invoke(error == null); catalogChanged?.Invoke(); });
        }

        void Change(RateDevice d, int hz, int before)
        {
            var build = UsbRates.Options(d).First(o => o.Hz == hz).Build;
            if (!Ask(T(build == RateBuild.NoPatch ? "UsbRate.Confirm" : "UsbRate.Confirm.Patch", d.Name, hz))) { Render(); return; }
            var wasOurs = changed.Contains(d.Instance);
            Work(T(installed == null ? "Interrupts.Working" : "UsbRate.Working"), () =>
            {
                // A driver that goes wrong can stop Windows from starting: each time a build goes in, a way back is needed before anything is written.
                if (ctx.UsbRates.Installed() != build && (ctx.CreateRestorePoint == null || !ctx.CreateRestorePoint("OpTicXoptimizer", m => ctx.Log?.Invoke(m)))) throw new UsbRateException("no-point");
                var ok = false;
                try { ctx.UsbRates.Set(ctx.Engine, d, hz); ok = true; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, d.Name, ok, "usb-rate"); }
            }, ok =>
            {
                if (!ok) return;
                trial = new Trial { Device = d, Before = before, WasOurs = wasOurs };
                Waiting = Countdown(trial);
            });
        }

        async Task Countdown(Trial t)
        {
            await wait();
            while (trial == t)
            {
                Back(t); await Current;
                if (trial == t) await Task.Delay(500); // something else was running
            }
        }

        void Keep() { trial = null; Message = T("UsbRate.Kept"); Render(); }

        void Back(Trial t)
        {
            if (t == null || !IsIdle) return;
            Work(T("UsbRate.Working"), () =>
            {
                if (t.WasOurs && t.Before > 0) ctx.UsbRates.Set(ctx.Engine, t.Device, t.Before); else ctx.UsbRates.Undo(ctx.Engine, t.Device.Instance);
                ctx.Activity?.Append(ActivityKind.Revert, t.Device.Name, true, "usb-rate");
            }, ok => { trial = null; if (ok) Message = T("UsbRate.WentBack"); });
        }

        void Undo(RateDevice d)
        {
            if (!changed.Contains(d.Instance)) { Message = T("Interrupts.Nothing"); Render(); return; }
            Work(T("UsbRate.Working"), () => { ctx.UsbRates.Undo(ctx.Engine, d.Instance); ctx.Activity?.Append(ActivityKind.Revert, d.Name, true, "usb-rate"); }, null);
        }

        void UndoAll()
        {
            if (ctx.UsbRates == null) return;
            if (!ctx.UsbRates.AnyChange(ctx.Engine)) { Message = T("Interrupts.Nothing"); return; }
            Work(T("UsbRate.Working"), () =>
            {
                Exception first = null;
                ctx.UsbRates.UndoAll(ctx.Engine, (k, e) => { first = first ?? e; ctx.Log?.Invoke("error | " + k + " | " + e.Message); });
                ctx.Activity?.Append(ActivityKind.Revert, "usb-rate", first == null);
                if (first != null) throw first;
            }, _ => trial = null);
        }

        void Pick()
        {
            var zip = pickZip?.Invoke();
            if (zip != null) Bring(T("UsbRate.Checking"), () => ctx.UsbRates.Import(zip));
        }

        void Download() { if (ctx.UsbRates.Fetch != null && Ask(T("UsbRate.Download.Confirm"))) Bring(T("UsbRate.Downloading"), ctx.UsbRates.Download); }

        void Bring(string busy, Func<int> work)
        {
            var count = 0; var offline = false;
            Run(busy, () =>
            {
                try { count = work(); }
                catch (System.IO.InvalidDataException) { }
                catch (System.Net.WebException e) { offline = true; ctx.Log?.Invoke("error | usb-rate | " + e.Message); }
                Read();
            }, () => Message = T(offline ? "UsbRate.Offline" : count == 0 ? "UsbRate.BadZip" : "UsbRate.Imported", count));
        }
    }
}
