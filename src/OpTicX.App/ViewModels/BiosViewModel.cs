using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    public class BiosItemRow : ObservableObject
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string What { get; set; }
        public string Advice { get; set; }
        public string Where { get; set; }
        public BiosState State { get; set; }
        public string StateText { get; set; }
        public string Category { get; set; }
        public string Icon => Category == "memory" ? "\uE964" : Category == "graphics" ? "\uE7F4" : Category == "boot" ? "\uE7E8" : Category == "power" ? "\uE945" : Category == "cpu" ? "\uE950" : "\uE713";
        public string Risk { get; set; }
        public bool IsHighRisk => Risk == "high";
        public string Benefit { get; set; } = "";
        public string Cons { get; set; } = "";
        public string Back { get; set; } = "";
        bool done;
        internal Action<BiosItemRow> DoneChanged;
        public bool Done { get => done; set { if (Set(ref done, value)) DoneChanged?.Invoke(this); } } // the user's own checklist; OpTicX cannot read these settings
        public bool HasGuide => Id == "xmp-expo";
        // "In your BIOS it is called «X» and is set to «Y»." when the maker's list has it.
        public string Found { get; set; } = "";
        public bool HasFound => Found.Length > 0;
        public string WindowsId { get; set; }
        public bool HasWindows => WindowsId != null;
    }

    /// <summary>BIOS page: reads the board and firmware, explains the settings that matter. It writes nothing: the actions are a confirmed restart into the firmware and opening the maker's support site.</summary>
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
        HardwareInfo hw;
        bool loading;
        IReadOnlyList<BiosItemRow> items = new BiosItemRow[0];

        public BiosViewModel(IFirmwareSource firmware, IHardwareSource hardware, OverclockContent overclock, BiosContent content, ICommandRunner commands,
            Func<string, bool> confirm, Action openOverclock, Localizer loc, Action<string> toast, Func<DateTime> today, Action<string> openCatalogItem = null, Action<string> openUrl = null)
        {
            this.firmware = firmware; this.hardware = hardware; this.overclock = overclock ?? OverclockContent.Empty; this.content = content ?? BiosContent.Empty;
            this.commands = commands; this.confirm = confirm; this.loc = loc; this.toast = toast; this.today = today ?? (() => DateTime.Today);
            ui = SynchronizationContext.Current;
            RebootToFirmware = new RelayCommand(_ => Reboot(), _ => CanReboot);
            OpenGuide = new RelayCommand(_ => openOverclock?.Invoke());
            OpenSupport = new RelayCommand(_ => Support(openUrl));
            OpenWindows = new RelayCommand(id => openCatalogItem?.Invoke(id as string), id => openCatalogItem != null && id is string);
            SetCategory = new RelayCommand(c => { category = (string)c; Raise(nameof(Category)); Filter(); });
            loc.LanguageChanged += (s, e) => { Raise(nameof(Categories)); Render(); };
            Load();
        }

        // ---- search, categories and the «Hecho» checklist
        readonly HashSet<string> done = new HashSet<string>();
        string doneFile, search = "", category = "all";
        IReadOnlyList<BiosItemRow> all = new BiosItemRow[0];
        public string DoneFile
        {
            get => doneFile;
            set { doneFile = value; try { if (value != null && File.Exists(value)) foreach (var l in File.ReadAllLines(value)) done.Add(l.Trim()); } catch (Exception) { } Render(); }
        }
        public string Search { get => search; set { if (Set(ref search, value ?? "")) Filter(); } }
        public string Category => category;
        public IReadOnlyList<ToolOption> Categories => new[] { "all" }.Concat(content.Items.Select(i => i.Category).Where(c => c != null).Distinct())
            .Select(c => new ToolOption { Id = c, Label = loc.Text("Bios.Cat." + c) }).ToList();
        public ICommand SetCategory { get; }
        void Filter() => Items = all.Where(i => (category == "all" || i.Category == category)
            && (search.Length == 0 || new[] { i.Name, i.What, i.Advice, i.Where }.Any(t => t != null && t.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0))).ToList();

        void MarkDone(BiosItemRow r)
        {
            if (r.Done) done.Add(r.Id); else done.Remove(r.Id);
            if (doneFile == null) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(doneFile)); SafeFile.WriteLines(doneFile, done); } catch (Exception e) { toast?.Invoke(e.Message); }
        }

        public RelayCommand RebootToFirmware { get; }
        public ICommand OpenGuide { get; }
        public ICommand OpenSupport { get; }
        public bool HasSupport => BiosSupport.Url(info?.BoardMaker) != null;
        public ICommand OpenWindows { get; }
        // Where the row states come from: the maker's own list, or general knowledge.
        public string ListText => info?.Settings != null ? string.Format(loc.Text("Bios.List.Read"), info.Settings.Count)
            : hw?.IsLaptop == true ? loc.Text("Bios.List.LaptopNone") : loc.Text("Bios.List.None");
        public Task LoadTask { get; private set; }
        public bool IsLoading { get => loading; private set => Set(ref loading, value); }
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
            foreach (var p in new[] { nameof(Board), nameof(Bios), nameof(BiosDate), nameof(BootMode), nameof(SecureBoot), nameof(CanReboot), nameof(HasSupport), nameof(ListText) }) Raise(p);
            RebootToFirmware?.RaiseCanExecuteChanged(); // RelayCommand is not hooked to CommandManager
        }

        void Post(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        void Load()
        {
            IsLoading = true;
            var done = new TaskCompletionSource<bool>();
            LoadTask = done.Task;
            Task.Run(() =>
            {
                FirmwareInfo f = null; RamReport r = null; HardwareInfo h = null;
                try { f = firmware?.Read(); } catch { }
                try { h = hardware?.Read(); if (h != null && h.Ram.Count > 0) r = RamAnalysis.Analyze(h, overclock); } catch { }
                return Tuple.Create(f, r, h);
            }).ContinueWith(t => Post(() =>
            {
                ram = t.Result.Item2; hw = t.Result.Item3; Info = t.Result.Item1 ?? new FirmwareInfo();
                Render(); IsLoading = false; done.TrySetResult(true);
            }));
        }

        void Render()
        {
            var now = today();
            all = content.Items.Select(i =>
            {
                var v = BiosRules.Judge(i, info, ram, now, hw);
                var st = v.State;
                return new BiosItemRow
                {
                    Id = i.Id, Name = loc.Pick(i.Name), What = loc.Pick(i.What), Advice = loc.Pick(i.Advice), Where = loc.Pick(i.Where),
                    Found = v.Setting == null ? "" : string.IsNullOrEmpty(v.Value) ? string.Format(loc.Text("Bios.Found.Name"), v.Setting) : string.Format(loc.Text("Bios.Found"), v.Setting, v.Value),
                    WindowsId = i.Windows,
                    State = st, StateText = loc.Text(v.Reason != null ? "Bios.Reason." + v.Reason : "Bios.State." + st), Category = i.Category, Risk = i.Risk, Done = done.Contains(i.Id), DoneChanged = MarkDone,
                    Benefit = i.Benefit == null ? "" : loc.Pick(i.Benefit), Cons = i.Cons == null ? "" : loc.Pick(i.Cons), Back = i.Back == null ? "" : loc.Pick(i.Back),
                };
            }).OrderBy(r => BiosRules.Rank(r.State)).ToList(); // stable: same-state items keep the file's order
            Filter();
            RaiseInfo();
        }

        // Opens the maker's site and says what to compare; the version there is for the user to read.
        void Support(Action<string> openUrl)
        {
            var url = BiosSupport.Url(info?.BoardMaker);
            if (url == null) return;
            openUrl?.Invoke(url);
            toast?.Invoke(string.Format(loc.Text(hw?.IsLaptop == true ? "Bios.Support.Laptop" : "Bios.Support.Opened"), info.BoardModel, info.BiosVersion ?? Dash, BiosDate));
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
