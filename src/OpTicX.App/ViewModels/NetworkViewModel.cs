using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Network;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    // One choice of the DNS card; Id null = automatic (no provider tweak on).
    public class DnsOption : ObservableObject
    {
        public string Id { get; set; }
        string label, servers;
        public string Label { get => label; set => Set(ref label, value); }
        public string Servers { get => servers; set => Set(ref servers, value); }
        public TweakRowViewModel Row { get; set; }
        bool selected;
        public bool IsSelected { get => selected; set => Set(ref selected, value); }
    }

    public class PingLine
    {
        public string Host { get; set; }
        public string Text { get; set; }
    }

    // Red: connection status (read only), DNS provider picker over the dns catalog rows, a ping on demand,
    // and the network catalog rows (the same instances the Catalog shows).
    public class NetworkViewModel : ObservableObject
    {
        public static readonly string[] PingHosts = { "1.1.1.1", "8.8.8.8", "9.9.9.9" };
        static readonly Dictionary<string, string> ProviderNames = new Dictionary<string, string>
        { ["dns-cloudflare"] = "Cloudflare", ["dns-google"] = "Google", ["dns-quad9"] = "Quad9" };

        readonly Localizer loc;
        readonly INetworkReader reader;
        readonly IPinger pinger;
        readonly ICommandRunner commands;
        readonly Action<string> toast;
        readonly SynchronizationContext ui;
        NetworkSnapshot snapshot;
        bool loading, pinging, switching;
        IReadOnlyList<PingLine> pingResults = new PingLine[0];

        public NetworkViewModel(IEnumerable<TweakRowViewModel> rows, Localizer loc, INetworkReader reader, IPinger pinger,
            ICommandRunner commands, Action<string> toast = null)
        {
            this.loc = loc; this.reader = reader; this.pinger = pinger; this.commands = commands; this.toast = toast;
            ui = SynchronizationContext.Current;
            var all = rows.ToList();
            // Withdrawn and info entries live in the Catalog only.
            Rows = all.Where(r => r.Category == "network" && !r.IsRetired && !r.IsInfo).OrderBy(r => r.Name, StringComparer.CurrentCulture).ToList();
            DnsOptions = new[] { new DnsOption { Label = loc.Text("Net.Dns.Auto"), Servers = loc.Text("Net.Dns.AutoHint") } }
                .Concat(all.Where(r => r.Category == "dns").OrderBy(r => r.Tweak.Id).Select(r => new DnsOption
                {
                    Id = r.Tweak.Id, Row = r,
                    Label = ProviderNames.TryGetValue(r.Tweak.Id, out var n) ? n : r.Name,
                    Servers = string.Join(" · ", r.Tweak.Changes.Where(c => c.Dns != null).SelectMany(c => c.Dns.Servers)),
                })).ToList();
            foreach (var o in DnsOptions.Where(o => o.Row != null))
                o.Row.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status) || e.PropertyName == nameof(TweakRowViewModel.ErrorMessage)) SyncSelection(); };
            loc.LanguageChanged += (s, e) => { DnsOptions[0].Label = loc.Text("Net.Dns.Auto"); DnsOptions[0].Servers = loc.Text("Net.Dns.AutoHint"); Raise(nameof(KindText)); Raise(nameof(SpeedText)); };
            SyncSelection();

            Refresh = new RelayCommand(_ => Load(), _ => !loading);
            Select = new RelayCommand(p => { var t = SelectDnsAsync(p as string); }, _ => !switching);
            FlushDns = new RelayCommand(_ => Flush());
            RunPing = new RelayCommand(_ => { var t = PingAsync(); }, _ => !pinging);
            Load();
        }

        public Localizer Localizer => loc;
        public IReadOnlyList<TweakRowViewModel> Rows { get; }
        public IReadOnlyList<DnsOption> DnsOptions { get; }
        // The Catalog hides the DNS rows, so their failure is shown here.
        public string DnsError => DnsOptions.Select(o => o.Row?.ErrorMessage).FirstOrDefault(e => e != null);
        public ICommand Refresh { get; }
        public ICommand Select { get; }
        public ICommand FlushDns { get; }
        public ICommand RunPing { get; }

        public NetworkSnapshot Snapshot { get => snapshot; private set { if (Set(ref snapshot, value)) { Raise(nameof(HasConnection)); Raise(nameof(KindText)); Raise(nameof(SpeedText)); } } }
        public bool HasConnection => snapshot != null;
        // Completes once the last read is shown (tests wait on it).
        public Task LoadTask { get; private set; }
        public bool IsLoading { get => loading; private set => Set(ref loading, value); }
        public string KindText => snapshot == null ? "" : loc.Text(snapshot.Kind == "wifi" ? "Net.Kind.Wifi" : snapshot.Kind == "cable" ? "Net.Kind.Cable" : "Net.Kind.Other");
        public string SpeedText => snapshot == null || snapshot.SpeedMbps <= 0 ? "—"
            : snapshot.SpeedMbps >= 1000 ? (snapshot.SpeedMbps / 1000.0).ToString("0.#", CultureInfo.CurrentCulture) + " Gb/s" : snapshot.SpeedMbps + " Mb/s";

        public bool IsPinging { get => pinging; private set => Set(ref pinging, value); }
        public IReadOnlyList<PingLine> PingResults { get => pingResults; private set => Set(ref pingResults, value); }

        void Post(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        void Load()
        {
            IsLoading = true;
            var done = new TaskCompletionSource<bool>();
            LoadTask = done.Task;
            Task.Run(() => { try { return reader.Read(); } catch { return null; } })
                .ContinueWith(t => Post(() => { Snapshot = t.Result; IsLoading = false; CommandManager.InvalidateRequerySuggested(); done.TrySetResult(true); }));
        }

        void SyncSelection()
        {
            var on = DnsOptions.FirstOrDefault(o => o.Row != null && o.Row.IsOn);
            foreach (var o in DnsOptions) o.IsSelected = o == (on ?? DnsOptions[0]);
            Raise(nameof(DnsError));
        }

        // One provider at a time: the one on is reverted first, so the saved original stays the user's own servers.
        public async Task SelectDnsAsync(string id)
        {
            var current = DnsOptions.FirstOrDefault(o => o.Row != null && o.Row.IsOn);
            if (switching || (current?.Id == id)) { SyncSelection(); return; }
            switching = true;
            try
            {
                if (current != null)
                {
                    await current.Row.ToggleAsync();
                    if (current.Row.IsOn || current.Row.HasError) return; // revert failed: DnsError shows it, nothing else changes
                }
                var target = DnsOptions.FirstOrDefault(o => o.Id == id && o.Row != null);
                if (target != null) await target.Row.ToggleAsync();
            }
            finally { switching = false; SyncSelection(); Load(); CommandManager.InvalidateRequerySuggested(); }
        }

        void Flush()
        {
            try
            {
                var r = commands.Run("ipconfig.exe", "/flushdns");
                toast?.Invoke(loc.Text(r.ExitCode == 0 ? "Net.Flush.Done" : "Net.Flush.Failed"));
            }
            catch (Exception) { toast?.Invoke(loc.Text("Net.Flush.Failed")); }
        }

        public async Task PingAsync()
        {
            if (pinging) return;
            IsPinging = true;
            PingResults = PingHosts.Select(h => new PingLine { Host = h, Text = loc.Text("Net.Ping.Running") }).ToList();
            var results = await Task.Run(() => PingHosts.Select(h =>
            {
                PingResult r; try { r = pinger.Ping(h, 4); } catch { r = new PingResult { LossPct = 100 }; }
                return new PingLine { Host = h, Text = r.AvgMs == null ? loc.Text("Net.NoReply")
                    : string.Format(loc.Text("Net.Ping.Result"), Math.Round(r.AvgMs.Value), r.LossPct) };
            }).ToList());
            PingResults = results;
            IsPinging = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}
