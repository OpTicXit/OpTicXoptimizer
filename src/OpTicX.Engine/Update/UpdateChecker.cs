using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace OpTicX.Engine.Update
{
    public class ReleaseInfo
    {
        public string Tag { get; set; }
        public Dictionary<string, string> Assets { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // name -> url
    }

    public interface IUpdateSource
    {
        ReleaseInfo Latest();
        byte[] Download(string url);
    }

    public class AvailableUpdate
    {
        public Version Version { get; set; }
        public string ZipName { get; set; }
        public string ZipUrl { get; set; }
        public string ManifestUrl { get; set; }
        public string SigUrl { get; set; }
    }

    public class UpdateChecker
    {
        public const string ManifestName = "update.json";
        public const string SigName = "update.json.sig";
        public static string ZipNameFor(Version v) => "OpTicX-" + v.ToString(3) + ".zip";

        readonly IUpdateSource _source;
        readonly Version _current;

        public UpdateChecker(IUpdateSource source, Version current) { _source = source; _current = current; }

        // Null when there is nothing newer or the release is incomplete; source errors propagate.
        public AvailableUpdate Check()
        {
            var r = _source.Latest();
            var v = ParseTag(r?.Tag);
            if (v == null || v <= Normalize(_current)) return null;
            var zip = ZipNameFor(v);
            if (!r.Assets.TryGetValue(zip, out var zipUrl) || !r.Assets.TryGetValue(ManifestName, out var man) || !r.Assets.TryGetValue(SigName, out var sig)) return null;
            return new AvailableUpdate { Version = v, ZipName = zip, ZipUrl = zipUrl, ManifestUrl = man, SigUrl = sig };
        }

        public static Version ParseTag(string tag)
        {
            var t = (tag ?? "").Trim().TrimStart('v', 'V');
            return Version.TryParse(t, out var v) && t.Count(c => c == '.') == 2 ? v : null;
        }

        static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    public class GitHubUpdateSource : IUpdateSource
    {
        public const string LatestUrl = "https://api.github.com/repos/OpTicXit/OpTicXoptimizer/releases/latest";
        const int TimeoutMs = 15000;
        const long MaxBytes = 200L * 1024 * 1024; // the app zip is well under 1 MB

#pragma warning disable 0649 // set by the serializer
        [DataContract] class Asset { [DataMember(Name = "name")] public string Name; [DataMember(Name = "browser_download_url")] public string Url; }
        [DataContract] class Release { [DataMember(Name = "tag_name")] public string Tag; [DataMember(Name = "assets")] public List<Asset> Assets; }
#pragma warning restore 0649

        public ReleaseInfo Latest() => ParseRelease(Get(LatestUrl, "application/vnd.github+json"));

        public static ReleaseInfo ParseRelease(byte[] json)
        {
            var rel = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(new MemoryStream(json));
            var info = new ReleaseInfo { Tag = rel.Tag };
            foreach (var a in rel.Assets ?? new List<Asset>())
                if (a?.Name != null && a.Url != null && a.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) info.Assets[a.Name] = a.Url;
            return info;
        }

        public byte[] Download(string url) => Get(url, "application/octet-stream");

        static byte[] Get(string url, string accept)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // net48 may not enable it by default
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "OpTicX";
            req.Accept = accept;
            req.Timeout = TimeoutMs;
            req.ReadWriteTimeout = TimeoutMs;
            using (var resp = req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[81920];
                for (int n; (n = s.Read(buf, 0, buf.Length)) > 0;)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > MaxBytes) throw new InvalidDataException("download larger than " + MaxBytes + " bytes");
                }
                return ms.ToArray();
            }
        }
    }
}
