using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace OpTicX.App.Network
{
    public class NetworkSnapshot
    {
        public string Name { get; set; }
        public string Kind { get; set; } // cable | wifi | other
        public long SpeedMbps { get; set; } // 0 = unknown
        public string Ipv4 { get; set; }
        public string Dns { get; set; }
    }

    // null = no connection.
    public interface INetworkReader { NetworkSnapshot Read(); }

    public class PingResult
    {
        public double? AvgMs { get; set; } // null = no reply at all
        public int LossPct { get; set; }
    }

    public interface IPinger { PingResult Ping(string host, int count); }

    public class WindowsNetworkReader : INetworkReader
    {
        public NetworkSnapshot Read()
        {
            var best = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                    && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(n => new { n, ip = n.GetIPProperties() })
                .Where(x => x.ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                .OrderBy(x => { try { return x.ip.GetIPv4Properties()?.Index ?? int.MaxValue; } catch (NetworkInformationException) { return int.MaxValue; } })
                .FirstOrDefault();
            if (best == null) return null;
            var t = best.n.NetworkInterfaceType;
            return new NetworkSnapshot
            {
                Name = best.n.Name,
                Kind = t == NetworkInterfaceType.Wireless80211 ? "wifi"
                    : t == NetworkInterfaceType.Ethernet || t == NetworkInterfaceType.GigabitEthernet ? "cable" : "other",
                SpeedMbps = best.n.Speed > 0 ? best.n.Speed / 1000000 : 0,
                Ipv4 = best.ip.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => a.Address.ToString()).FirstOrDefault() ?? "",
                Dns = string.Join(", ", best.ip.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString())),
            };
        }
    }

    public class WindowsPinger : IPinger
    {
        public PingResult Ping(string host, int count)
        {
            int ok = 0; long total = 0;
            using (var p = new Ping())
                for (int i = 0; i < count; i++)
                {
                    try { var r = p.Send(host, 1000); if (r.Status == IPStatus.Success) { ok++; total += r.RoundtripTime; } }
                    catch (PingException) { }
                }
            return new PingResult { AvgMs = ok == 0 ? (double?)null : (double)total / ok, LossPct = (count - ok) * 100 / count };
        }
    }
}
