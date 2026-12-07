using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // IPv4 DNS servers of one interface. Read from the Tcpip registry key (empty NameServer = from DHCP),
    // written with netsh because a registry write alone is not picked up until the adapter restarts.
    public class DnsChange : IChange
    {
        public const string InterfacesRoot = @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        public const string ConnectionRoot = @"HKLM\SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}";

        readonly string _guid, _connection, _applied;
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;

        public DnsChange(string interfaceGuid, string connectionName, IEnumerable<string> servers, IRegistry reg, ICommandRunner runner)
        { _guid = interfaceGuid; _connection = connectionName; _applied = string.Join(",", servers); _reg = reg; _runner = runner; }

        public string Key { get { return "dns:" + _guid; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _applied; } }
        public string DefaultValue { get { return Values.Absent; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var list = Split(_reg.GetValue(InterfacesRoot + "\\" + _guid, "NameServer") as string);
            return list.Length == 0 ? Values.Absent : string.Join(",", list);
        }

        static string[] Split(string v) { return (v ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries); }

        public static bool IsIpv4(string ip)
        {
            IPAddress a;
            return ip != null && IPAddress.TryParse(ip, out a) && a.AddressFamily == AddressFamily.InterNetwork && a.ToString() == ip;
        }

        public void Write(string value)
        {
            var name = "name=\"" + _connection + "\"";
            if (value == Values.Absent)
            {
                // A static-IP adapter gets no DNS from DHCP; switching it would leave it without DNS.
                var dhcp = _reg.GetValue(InterfacesRoot + "\\" + _guid, "EnableDHCP");
                if (dhcp is int && (int)dhcp == 0) throw new InvalidOperationException("adapter '" + _connection + "' has a fixed IP; its DNS servers are left as they are");
                Run("interface ipv4 set dnsservers " + name + " source=dhcp");
                return;
            }
            var ips = Split(value);
            if (ips.Length == 0 || ips.Any(i => !IsIpv4(i))) throw new ArgumentException("dns value must be IPv4 addresses, got '" + value + "'");
            Run("interface ipv4 set dnsservers " + name + " source=static address=" + ips[0] + " register=primary validate=no");
            for (int i = 1; i < ips.Length; i++)
                Run("interface ipv4 add dnsservers " + name + " address=" + ips[i] + " index=" + (i + 1) + " validate=no");
        }

        void Run(string args)
        {
            var r = _runner.Run("netsh.exe", args);
            if (r.ExitCode != 0) throw new InvalidOperationException("netsh failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
