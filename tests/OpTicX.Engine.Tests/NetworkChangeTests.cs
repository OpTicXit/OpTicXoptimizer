using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class NetworkChangeTests
{
    const string Root = DnsChange.InterfacesRoot + "\\";
    const string Conn = DnsChange.ConnectionRoot + "\\";
    readonly FakeRegistry _reg = new FakeRegistry();
    readonly FakeCommandRunner _run = new FakeCommandRunner();
    bool FailAdd;
    string[] Present = { "{A}", "{B}", "{C}", "{D}", "{E}" };

    void Iface(string guid, string dhcp = null, string[] fixedIps = null, string name = null)
    {
        _reg.Keys.Add(Root + guid);
        if (dhcp != null) _reg.SetValue(Root + guid, "DhcpIPAddress", dhcp, RegistryValueKind.String);
        if (fixedIps != null) _reg.SetValue(Root + guid, "IPAddress", fixedIps, RegistryValueKind.MultiString);
        if (name != null) _reg.SetValue(Conn + guid + "\\Connection", "Name", name, RegistryValueKind.String);
    }

    static TweakDefinition Dns(params string[] ips) => new TweakDefinition
    { Id = "dns-x", Type = "toggle", Changes = new List<ChangeSpec> { new ChangeSpec { Dns = new DnsSpec { Servers = ips.ToList() } } } };

    DnsChange Change(string guid = "{A}") => new DnsChange(guid, "Ethernet", new[] { "1.1.1.1", "1.0.0.1" }, _reg, _run);

    [Fact] public void Dns_Expands_OnlyInterfacesWithAddressAndName()
    {
        Iface("{B}", dhcp: "192.168.1.5", name: "Wi-Fi");
        Iface("{A}", fixedIps: new[] { "10.0.0.2" }, name: "Ethernet");
        Iface("{C}", dhcp: "0.0.0.0", fixedIps: new[] { "0.0.0.0" }, name: "Unplugged");
        Iface("{D}", dhcp: "10.1.1.1"); // no connection name
        Iface("{E}");
        var list = new ChangeFactory(_reg, _run, null, null, () => Present).Create(Dns("1.1.1.1", "1.0.0.1"));
        Assert.Equal(new[] { "dns:{A}", "dns:{B}" }, list.Select(c => c.Key).ToArray());
        Assert.All(list, c => Assert.Equal("1.1.1.1,1.0.0.1", c.AppliedValue));
    }

    [Fact] public void Dns_NoInterfaces_IsNotCompatible()
    {
        var engine = Engine();
        Assert.Equal(TweakState.NotCompatible, engine.Detect(Dns("1.1.1.1")));
    }

    [Fact] public void Dns_ReadCurrent_EmptyIsAbsent_AndNormalisesSeparators()
    {
        Assert.Equal(Values.Absent, Change().ReadCurrent());
        _reg.SetValue(Root + "{A}", "NameServer", "", RegistryValueKind.String);
        Assert.Equal(Values.Absent, Change().ReadCurrent());
        _reg.SetValue(Root + "{A}", "NameServer", "1.1.1.1 1.0.0.1", RegistryValueKind.String);
        Assert.Equal("1.1.1.1,1.0.0.1", Change().ReadCurrent());
    }

    [Fact] public void Dns_Write_Absent_RunsDhcp()
    {
        Change().Write(Values.Absent);
        Assert.Equal(new[] { "netsh.exe|interface ipv4 set dnsservers name=\"Ethernet\" source=dhcp" }, Calls());
    }

    [Fact] public void Dns_Write_List_RunsSetThenAdd()
    {
        Change().Write("9.9.9.9,149.112.112.112");
        Assert.Equal(new[] {
            "netsh.exe|interface ipv4 set dnsservers name=\"Ethernet\" source=static address=9.9.9.9 register=primary validate=no",
            "netsh.exe|interface ipv4 add dnsservers name=\"Ethernet\" address=149.112.112.112 index=2 validate=no" }, Calls());
    }

    [Fact] public void Dns_Write_BadIp_Throws_AndFailureThrows()
    {
        Assert.Throws<ArgumentException>(() => Change().Write("1.1.1.1,evil & del"));
        Assert.Throws<ArgumentException>(() => Change().Write("::1"));
        Assert.Empty(_run.Calls);
        _run.Default = new CommandResult { ExitCode = 1, Output = "no" };
        Assert.Throws<InvalidOperationException>(() => Change().Write(Values.Absent));
    }

    // The fake netsh writes NameServer the way Windows does, so the engine's backup and revert run end to end.
    TweakEngine Engine()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-net-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var factory = new ChangeFactory(_reg, new NetshFake(_reg, _run, this), null, null, () => Present);
        return new TweakEngine(new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json")), factory.Create, t => true, s => { }, () => false);
    }

    class NetshFake : ICommandRunner
    {
        readonly FakeRegistry reg; readonly FakeCommandRunner log; readonly NetworkChangeTests owner;
        public NetshFake(FakeRegistry r, FakeCommandRunner l, NetworkChangeTests o) { reg = r; log = l; owner = o; }
        public CommandResult Run(string exe, string args)
        {
            log.Run(exe, args);
            if (owner.FailAdd && args.Contains(" add ")) return new CommandResult { ExitCode = 1, Output = "x" };
            var p = Root + "{A}";
            var cur = reg.GetValue(p, "NameServer") as string ?? "";
            string ip(string a) => a.Split(new[] { "address=" }, StringSplitOptions.None)[1].Split(' ')[0];
            if (args.Contains("source=dhcp")) reg.SetValue(p, "NameServer", "", RegistryValueKind.String);
            else if (args.Contains(" set ")) reg.SetValue(p, "NameServer", ip(args), RegistryValueKind.String);
            else reg.SetValue(p, "NameServer", cur + "," + ip(args), RegistryValueKind.String);
            return new CommandResult { ExitCode = 0, Output = "" };
        }
    }

    [Fact] public void Dns_ApplyThenRevert_RestoresOriginalStatic()
    {
        Iface("{A}", dhcp: "10.0.0.2", name: "Ethernet");
        _reg.SetValue(Root + "{A}", "NameServer", "192.168.1.1,192.168.1.2", RegistryValueKind.String);
        var e = Engine();
        e.Apply(Dns("1.1.1.1", "1.0.0.1"));
        Assert.Equal(TweakState.Applied, e.Detect(Dns("1.1.1.1", "1.0.0.1")));
        e.Revert(Dns("1.1.1.1", "1.0.0.1"));
        Assert.Equal("192.168.1.1,192.168.1.2", _reg.GetValue(Root + "{A}", "NameServer"));
    }

    [Fact] public void Dns_ApplyThenRevert_FromDhcp_GoesBackToDhcp()
    {
        Iface("{A}", dhcp: "10.0.0.2", name: "Ethernet");
        var e = Engine();
        e.Apply(Dns("8.8.8.8", "8.8.4.4"));
        Assert.Equal("8.8.8.8,8.8.4.4", _reg.GetValue(Root + "{A}", "NameServer"));
        e.Revert(Dns("8.8.8.8", "8.8.4.4"));
        Assert.EndsWith("source=dhcp", _run.Calls.Last().Value);
        Assert.Equal("", _reg.GetValue(Root + "{A}", "NameServer"));
    }

    [Fact] public void Dns_SwitchProvider_KeepsTheOriginalBackup()
    {
        Iface("{A}", dhcp: "10.0.0.2", name: "Ethernet");
        _reg.SetValue(Root + "{A}", "NameServer", "192.168.1.1", RegistryValueKind.String);
        var e = Engine();
        e.Apply(Dns("1.1.1.1", "1.0.0.1"));
        e.Revert(Dns("1.1.1.1", "1.0.0.1"));
        e.Apply(Dns("8.8.8.8", "8.8.4.4"));
        e.Revert(Dns("8.8.8.8", "8.8.4.4"));
        Assert.Equal("192.168.1.1", _reg.GetValue(Root + "{A}", "NameServer"));
    }

    [Fact] public void TcpipInterface_Expands_PerInterfaceRegistryChange()
    {
        Iface("{B}", dhcp: "192.168.1.5");
        Iface("{A}", fixedIps: new[] { "10.0.0.2" });
        Iface("{C}");
        var t = new TweakDefinition { Id = "n", Type = "toggle", Changes = new List<ChangeSpec> { new ChangeSpec {
            TcpipInterface = new TcpipInterfaceSpec { Name = "TcpAckFrequency", Kind = "dword", Applied = "1", Default = Values.Absent } } } };
        var list = new ChangeFactory(_reg, _run, null, null, () => Present).Create(t);
        Assert.Equal(new[] { "registry:" + Root + "{A}\\TcpAckFrequency", "registry:" + Root + "{B}\\TcpAckFrequency" }, list.Select(c => c.Key).ToArray());
    }

    [Fact] public void Validator_RejectsBadDnsServer()
    {
        Assert.False(DnsChange.IsIpv4("1.1.1"));
        Assert.False(DnsChange.IsIpv4("2606:4700::1111"));
        Assert.False(DnsChange.IsIpv4("1.1.1.1 & x"));
        Assert.True(DnsChange.IsIpv4("149.112.112.112"));
    }

    [Fact] public void Dns_SkipsInterfacesOfRemovedAdapters_AndNamesWithQuotes()
    {
        Iface("{A}", dhcp: "10.0.0.2", name: "Ethernet");
        Iface("{OLD}", dhcp: "10.0.0.9", name: "Old dongle");
        Iface("{B}", dhcp: "10.0.0.3", name: "bad\" name");
        var list = new ChangeFactory(_reg, _run, null, null, () => new[] { "{A}", "{B}" }).Create(Dns("1.1.1.1"));
        Assert.Equal(new[] { "dns:{A}" }, list.Select(c => c.Key).ToArray());
    }

    [Fact] public void Dns_WriteAbsent_OnStaticIpAdapter_Throws_AndRunsNothing()
    {
        _reg.SetValue(Root + "{A}", "EnableDHCP", 0, RegistryValueKind.DWord);
        Assert.Throws<InvalidOperationException>(() => Change().Write(Values.Absent));
        Assert.Empty(_run.Calls);
    }

    // It had no servers before OpTicX: undoing takes them away again instead of failing.
    [Fact] public void Dns_ApplyThenRevert_FixedIpWithoutServers_ClearsThem()
    {
        Iface("{A}", fixedIps: new[] { "10.0.0.2" }, name: "Ethernet");
        _reg.SetValue(Root + "{A}", "EnableDHCP", 0, RegistryValueKind.DWord);
        var e = Engine();
        e.Apply(Dns("1.1.1.1", "1.0.0.1"));
        e.Revert(Dns("1.1.1.1", "1.0.0.1"));
        Assert.Equal("interface ipv4 set dnsservers name=\"Ethernet\" source=static address=none validate=no", _run.Calls.Last().Value);
    }

    // The user's own servers on a fixed IP: Windows' defaults would leave the PC without internet.
    [Fact] public void Dns_Defaults_FixedIp_LeaveTheServersAlone()
    {
        Iface("{A}", fixedIps: new[] { "10.0.0.2" }, name: "Ethernet");
        _reg.SetValue(Root + "{A}", "EnableDHCP", 0, RegistryValueKind.DWord);
        _reg.SetValue(Root + "{A}", "NameServer", "1.1.1.1,1.0.0.1", RegistryValueKind.String);
        Assert.Throws<InvalidOperationException>(() => Engine().RestoreDefaults(Dns("1.1.1.1", "1.0.0.1")));
        Assert.Equal("1.1.1.1,1.0.0.1", _reg.GetValue(Root + "{A}", "NameServer"));
    }

    [Fact] public void Dns_SecondNetshCallFails_KeepsTheOriginalBackup()
    {
        Iface("{A}", dhcp: "10.0.0.2", name: "Ethernet");
        _reg.SetValue(Root + "{A}", "NameServer", "192.168.1.1", RegistryValueKind.String);
        var e = Engine();
        FailAdd = true;
        Assert.Throws<InvalidOperationException>(() => e.Apply(Dns("1.1.1.1", "1.0.0.1")));
        FailAdd = false;
        e.RevertSaved(Dns("1.1.1.1", "1.0.0.1"));
        Assert.Equal("192.168.1.1", _reg.GetValue(Root + "{A}", "NameServer"));
    }

    string[] Calls() => _run.Calls.Select(c => c.Key + "|" + c.Value).ToArray();
}
