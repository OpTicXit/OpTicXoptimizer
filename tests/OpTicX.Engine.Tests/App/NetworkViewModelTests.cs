using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.Network;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class NetworkViewModelTests : IDisposable
{
    // All DNS tweaks write the same adapter setting, like the real ones do.
    class Adapter { public string Dns = Values.Absent; public List<string> Writes = new List<string>(); }
    class DnsFake : IChange
    {
        readonly Adapter a;
        public DnsFake(Adapter a, string servers) { this.a = a; AppliedValue = servers; }
        public string Key => "dns:{A}";
        public Scope Scope => Scope.Machine;
        public string AppliedValue { get; }
        public string DefaultValue => Values.Absent;
        public bool TargetExists() => true;
        public string ReadCurrent() => a.Dns;
        public void Write(string value) { a.Dns = value; a.Writes.Add(value); }
    }

    class Reader : INetworkReader { public NetworkSnapshot Next; public NetworkSnapshot Read() => Next; }
    class Pinger : IPinger { public Func<string, PingResult> F = h => new PingResult { AvgMs = 12.4, LossPct = 0 }; public PingResult Ping(string host, int count) => F(host); }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-net-" + Guid.NewGuid().ToString("N"));
    readonly Adapter adapter = new Adapter();
    readonly Localizer loc;
    readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });
    readonly FakeCommandRunner commands = new FakeCommandRunner();
    readonly List<string> toasts = new List<string>();
    readonly Reader reader = new Reader();
    readonly Pinger pinger = new Pinger();
    List<TweakRowViewModel> rows;

    public NetworkViewModelTests() { loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("en-US")); }
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    static TweakDefinition Def(string id, string cat, params string[] servers) => new TweakDefinition
    {
        Id = id, Category = cat, Risk = "low", Type = "toggle", Profiles = new List<string>(),
        Name = new LocalizedText { Es = id, En = id }, Does = new LocalizedText { Es = "", En = "" },
        Changes = new List<ChangeSpec> { new ChangeSpec { Dns = servers.Length == 0 ? null : new DnsSpec { Servers = servers.ToList() } } },
    };

    NetworkViewModel Vm()
    {
        var defs = new[] { Def("dns-cloudflare", "dns", "1.1.1.1", "1.0.0.1"), Def("dns-google", "dns", "8.8.8.8", "8.8.4.4"), Def("nagle-off", "network"), Def("x", "system") };
        var other = new FakeChange("k", "0", "1", "0");
        var ctx = new CliContext
        {
            Catalog = new Catalog { Tweaks = defs.ToList() },
            Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json")),
                t => t.Category == "dns" ? new IChange[] { new DnsFake(adapter, string.Join(",", t.Changes[0].Dns.Servers)) } : new IChange[] { other },
                t => true, s => { }, () => false),
        };
        rows = defs.Select(d => new TweakRowViewModel(d, ctx, loc, runner)).ToList();
        return new NetworkViewModel(rows, loc, reader, pinger, commands, toasts.Add);
    }

    static string Selected(NetworkViewModel vm) => vm.DnsOptions.Single(o => o.IsSelected).Id;

    [Fact] public void Rows_AreOnlyNetworkCategory_AndDnsOptionsStartAutomatic()
    {
        var vm = Vm();
        Assert.Equal(new[] { "nagle-off" }, vm.Rows.Select(r => r.Tweak.Id));
        Assert.Equal(new string[] { null, "dns-cloudflare", "dns-google" }, vm.DnsOptions.Select(o => o.Id));
        Assert.Equal("1.1.1.1 · 1.0.0.1", vm.DnsOptions[1].Servers);
        Assert.Null(Selected(vm));
    }

    [Fact] public async Task Network_SelectDns_RevertsPreviousThenApplies_AndAutomaticRestoresOriginal()
    {
        adapter.Dns = "192.168.1.1";
        var vm = Vm();
        await vm.SelectDnsAsync("dns-cloudflare");
        Assert.Equal("1.1.1.1,1.0.0.1", adapter.Dns);
        Assert.Equal("dns-cloudflare", Selected(vm));
        // The providers share one saved original: the others must not read as reverted by Windows.
        Assert.Equal(RowStatus.NotApplied, rows.Single(r => r.Tweak.Id == "dns-google").Status);
        await vm.SelectDnsAsync("dns-google");
        Assert.Equal(new[] { "1.1.1.1,1.0.0.1", "192.168.1.1", "8.8.8.8,8.8.4.4" }, adapter.Writes);
        Assert.Equal("dns-google", Selected(vm));
        await vm.SelectDnsAsync(null);
        Assert.Equal("192.168.1.1", adapter.Dns);
        Assert.Null(Selected(vm));
    }

    [Fact] public async Task Network_SelectSameDns_DoesNothing()
    {
        var vm = Vm();
        await vm.SelectDnsAsync(null);
        Assert.Empty(adapter.Writes);
        await vm.SelectDnsAsync("dns-google");
        await vm.SelectDnsAsync("dns-google");
        Assert.Single(adapter.Writes);
    }

    [Fact] public async Task Network_NoConnection_ShowsNoConnection()
    {
        reader.Next = null;
        var vm = Vm();
        Assert.True(await vm.LoadTask.InTime());
        Assert.False(vm.HasConnection);
        Assert.Equal("—", vm.SpeedText);
    }

    [Fact] public async Task Network_Connection_ShowsKindAndSpeed()
    {
        reader.Next = new NetworkSnapshot { Name = "Ethernet", Kind = "cable", SpeedMbps = 1000, Ipv4 = "10.0.0.2", Dns = "1.1.1.1" };
        var vm = Vm();
        Assert.True(await vm.LoadTask.InTime());
        Assert.True(vm.HasConnection);
        Assert.Equal("Net.Kind.Cable", vm.KindText);
        Assert.Equal("1 Gb/s", vm.SpeedText);
    }

    [Fact] public async Task Network_PingNoReply_ShowsNoReply_AndThrowingPingerCountsAsLoss()
    {
        pinger.F = h => h == "1.1.1.1" ? new PingResult { AvgMs = null, LossPct = 100 } : h == "8.8.8.8" ? throw new InvalidOperationException() : new PingResult { AvgMs = 12.4, LossPct = 25 };
        var vm = Vm();
        await vm.PingAsync();
        Assert.Equal(new[] { "1.1.1.1", "8.8.8.8", "9.9.9.9" }, vm.PingResults.Select(p => p.Host));
        Assert.Equal("Net.NoReply", vm.PingResults[0].Text);
        Assert.Equal("Net.NoReply", vm.PingResults[1].Text);
        Assert.False(vm.IsPinging);
    }

    [Fact] public void FlushDns_RunsIpconfig_AndToastsFailure()
    {
        var vm = Vm();
        vm.FlushDns.Execute(null);
        Assert.Equal("ipconfig.exe", commands.Calls.Single().Key);
        Assert.Equal("/flushdns", commands.Calls.Single().Value);
        commands.Default = new CommandResult { ExitCode = 1, Output = "" };
        vm.FlushDns.Execute(null);
        Assert.Equal(new[] { "Net.Flush.Done", "Net.Flush.Failed" }, toasts);
    }
}
