using System;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Drivers
{
    public static class DriverTypeKey
    {
        public const string Wifi = "wifi";

        static readonly Guid NetClass = new Guid("4d36e972-e325-11ce-bfc1-08002be10318");
        static readonly Regex WifiName = new Regex(
            @"(?i)wi-?fi|wireless|wlan|802\.11|\Anetwtw|\Anetwlv|rtwlan|mtkwl|\Aathw|bcmwl|qcamain",
            RegexOptions.CultureInvariant);

        // Only the Net class is split: Wi-Fi adapters get their own key, everything else the class GUID.
        public static string For(Guid classGuid, string name)
        {
            if (classGuid == NetClass && name != null && WifiName.IsMatch(name)) return Wifi;
            return "{" + classGuid.ToString("D").ToLowerInvariant() + "}";
        }
    }
}
