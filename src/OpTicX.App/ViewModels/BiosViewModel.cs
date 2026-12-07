using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    public class BiosItemRow
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string What { get; set; }
        public string Advice { get; set; }
        public string Where { get; set; }
        public BiosState State { get; set; }
        public string StateText { get; set; }
        public bool HasGuide => Id == "xmp-expo";
    }

    /// <summary>BIOS page: reads the board and firmware, explains the settings that matter. The only action is a confirmed restart into the firmware.</summary>
    public class BiosViewModel : ObservableObject
    {
        const string Dash = "—";
        readonly IFirmwareSource firmware;
        readonly IHardwareSource hardware;
        readonly OverclockContent overclock;
        readonly BiosContent content;
        readonly ICommandRunner commands;
        readonly Func<string, bool> confirm;
        readonly Localizer loc;
        readonly Action<string> toast;
        readonly Func<DateTime> today;
        readonly SynchronizationContext ui;
        FirmwareInfo info;
        RamReport ram;
        bool loading;
        IReadOnlyList<BiosItemRow> items = new BiosItemRow[0];

        public BiosViewModel(IFirmwareSource firmware, IHardwareSource hardware, OverclockContent overclock, BiosContent content, ICommandRunner commands,
            Func<string, bool> confirm, Action openOverclock, Localizer loc, Action<string> toast, Func<DateTime> today)
        {
            this.firmware = firmware; this.hardware = hardware; this.overclock = overclock ?? OverclockContent.Empty; this.content = content ?? BiosContent.Empty;
            this.commands = commands; this.confirm = confirm; this.loc = loc; this.toast = toast; this.today = today ?? (() => DateTime.Today);
            ui = SynchronizationContext.Current;
            RebootToFirmware = new RelayCommand(_ => Reboot(), _ => CanReboot);
            OpenGuide = new RelayCommand(_ => openOverclock?.Invoke());
            Refresh = new RelayCommand(_ => Load(), _ => !loading);
            loc.LanguageChanged += (s, e) => Render();
            Load();
        }

        public RelayCommand RebootToFirmware { get; }
        public ICommand OpenGuide { get; }
        public RelayCommand Refresh { get; }
        public Task LoadTask { get; private set; }
        public bool IsLoading { get => loading; private set { if (Set(ref loading, value)) Refresh?.RaiseCanExecuteChanged(); } }
        public FirmwareInfo Info { get => info; private set { if (Set(ref info, value)) RaiseInfo(); } }
        public IReadOnlyList<BiosItemRow> Items { get => items; private set => Set(ref items, value); }
        public bool CanReboot => info?.Uefi == true;

        public string Board => Join(info?.BoardMaker, info?.BoardModel);
        public string Bios => Join(info?.BiosMaker, info?.BiosVersion);
        public string BiosDate => info?.BiosDate == null ? Dash : info.BiosDate.Value.ToString("d", CultureInfo.CurrentCulture);
        public string BootMode => info?.Uefi == null ? Dash : loc.Text(info.Uefi.Value ? "Bios.Mode.Uefi" : "Bios.Mode.Legacy");
        public string SecureBoot => info?.SecureBoot == null ? Dash : loc.Text(info.SecureBoot.Value ? "Bios.On" : "Bios.Off");

        static string Join(string a, string b)
        {
            var s = string.Join(" ", new[] { a, b }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return s.Length == 0 ? Dash : s;
        }

        void RaiseInfo()
        {
            foreach (var p in new[] { nameof(Board), nameof(Bios), nameof(BiosDate), nameof(BootMode), nameof(SecureBoot), nameof(CanReboot) }) Raise(p);
            RebootToFirmware?.RaiseCanExecuteChanged(); // RelayCommand is not hooked to CommandManager
            Refresh?.RaiseCanExecuteChanged();
        }

        void Post(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        void Load()
        {
            IsLoading = true;
            var done = new TaskCompletionSource<bool>();
            LoadTask = done.Task;
            Task.Run(() =>
            {
                FirmwareInfo f = null; RamReport r = null;
                try { f = firmware?.Read(); } catch { }
                try { var hw = hardware?.Read(); if (hw != null && hw.Ram.Count > 0) r = RamAnalysis.Analyze(hw, overclock); } catch { }
                return Tuple.Create(f, r);
            }).ContinueWith(t => Post(() =>
            {
                ram = t.Result.Item2; Info = t.Result.Item1 ?? new FirmwareInfo();
                Render(); IsLoading = false; done.TrySetResult(true);
            }));
        }

        void Render()
        {
            var now = today();
            Items = content.Items.Select(i =>
            {
                var st = BiosRules.StateOf(i.Id, info, ram, now);
                return new BiosItemRow
                {
                    Id = i.Id, Name = loc.Pick(i.Name), What = loc.Pick(i.What), Advice = loc.Pick(i.Advice), Where = loc.Pick(i.Where),
                    State = st, StateText = loc.Text("Bios.State." + st),
                };
            }).ToList();
            RaiseInfo();
        }

        void Reboot()
        {
            if (!CanReboot) return; // legacy or unknown boot mode: /fw needs UEFI
            if (confirm == null || !confirm(loc.Text("Bios.Reboot.Confirm"))) return;
            try
            {
                var r = commands.Run("shutdown.exe", "/r /fw /t 5");
                if (r.ExitCode != 0) toast?.Invoke(loc.Text("Bios.Reboot.Failed") + " " + r.Output);
            }
            catch (Exception e) { toast?.Invoke(loc.Text("Bios.Reboot.Failed") + " " + e.Message); }
        }
    }
}
