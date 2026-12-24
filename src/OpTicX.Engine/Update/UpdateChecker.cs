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

    // Whether installing restarts this PC. Unknown: the signed manifest could not be read.
    public enum RestartNeed { No, Yes, Unknown }

    public class AvailableUpdate
    {
        public RestartNeed Restart { get; set; }
        public Version Version { get; set; }
        public string ZipName { get; set; }
        public string ZipUrl { get; set; }
        public string ManifestUrl { get; set; }
        public string SigUrl { get; set; }
    }

    public class UpdateChecker
    {
        public const string ManifestName = "update.json";
        public const string SigName = "update.json.sig2";      // the current key's
        public const string LegacySigName = "update.json.sig"; // the first key's: only 0.9.9 and older read it, this app never does
        public static string ZipNameFor(Version v) => "OpTicX-" + v.ToString(3) + ".zip";

        readonly IUpdateSource _source;
        readonly Version _current;
        readonly IReadOnlyList<string> _keys;
        readonly Func<Version, bool> _reapplyDue;

        // reapplyDue: would this PC re-apply its profile (and restart) for a release that requires it since that version?
        // Null = never ask, so Restart stays No.
        public UpdateChecker(IUpdateSource source, Version current, IReadOnlyList<string> publicKeys = null, Func<Version, bool> reapplyDue = null)
        { _source = source; _current = current; _keys = publicKeys; _reapplyDue = reapplyDue; }

        // Says the same thing ProfileReapply.IsDue will say after installing. Only a signed manifest is believed.
        RestartNeed Restart(AvailableUpdate u)
        {
            if (_reapplyDue == null || _keys == null || !_reapplyDue(new Version(int.MaxValue, 0, 0))) return RestartNeed.No; // no saved profile: never restarts
            try
            {
                var bytes = _source.Download(u.ManifestUrl);
                if (!UpdateSignature.Verify(bytes, System.Text.Encoding.ASCII.GetString(_source.Download(u.SigUrl)), _keys)) return RestartNeed.Unknown;
                var m = UpdateManifest.Parse(bytes);
                if (m.Version != u.Version.ToString(3)) return RestartNeed.Unknown;
                if (string.IsNullOrEmpty(m.ReapplySince)) return RestartNeed.No;
                return Version.TryParse(m.ReapplySince, out var since) ? (_reapplyDue(since) ? RestartNeed.Yes : RestartNeed.No) : RestartNeed.Unknown;
            }
            catch (Exception) { return RestartNeed.Unknown; }
        }

        // Null when there is nothing newer or the release is incomplete; source errors propagate.
        public AvailableUpdate Check()
        {
            var r = _source.Latest();
            var v = ParseTag(r?.Tag);
            if (v == null || v <= Normalize(_current)) return null;
            var zip = ZipNameFor(v);
            if (!r.Assets.TryGetValue(zip, out var zipUrl) || !r.Assets.TryGetValue(ManifestName, out var man) || !r.Assets.TryGetValue(SigName, out var sig)) return null;
            var u = new AvailableUpdate { Version = v, ZipName = zip, ZipUrl = zipUrl, ManifestUrl = man, SigUrl = sig };
            u.Restart = Restart(u);
            return u;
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

        public const string PageUrl = "https://github.com/OpTicXit/OpTicXoptimizer/releases/latest";
        const string DownloadUrl = "https://github.com/OpTicXit/OpTicXoptimizer/releases/download/";

        // GitHub's API may answer with what it knew up to a minute ago, so right after a release the first check said there was nothing new.
        // Its web page always knows; the API stays for when the page fails or the release is not complete.
        public ReleaseInfo Latest() => Latest(Redirect, () => ParseRelease(Get(LatestUrl, "application/vnd.github+json")));

        /// <summary>redirect: where a page sends the browser (null = nowhere); throws when the page is not there.</summary>
        public static ReleaseInfo Latest(Func<string, string> redirect, Func<ReleaseInfo> api)
        {
            try
            {
                var to = redirect(PageUrl) ?? "";
                var tag = to.Substring(to.LastIndexOf('/') + 1);
                var v = UpdateChecker.ParseTag(tag);
                if (v != null && to == PageUrl.Replace("/latest", "/tag/" + tag))
                {
                    var info = new ReleaseInfo { Tag = tag };
                    foreach (var name in new[] { UpdateChecker.ZipNameFor(v), UpdateChecker.ManifestName, UpdateChecker.SigName }) info.Assets[name] = DownloadUrl + tag + "/" + name;
                    redirect(info.Assets[UpdateChecker.SigName]); // signed last: with it there, the release is whole
                    return info;
                }
            }
            catch (Exception e) when (e is WebException || e is IOException) { }
            return api();
        }

        static string Redirect(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "HEAD"; req.UserAgent = "OpTicX"; req.AllowAutoRedirect = false; req.Timeout = TimeoutMs;
            using (var resp = req.GetResponse()) return resp.Headers["Location"];
        }

        public static ReleaseInfo ParseRelease(byte[] json)
        {
            var rel = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(new MemoryStream(json));
            var info = new ReleaseInfo { Tag = rel.Tag };
            foreach (var a in rel.Assets ?? new List<Asset>())
                if (a?.Name != null && a.Url != null && a.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) info.Assets[a.Name] = a.Url;
            return info;
        }

        public byte[] Download(string url) => Get(url, "application/octet-stream");

        public static byte[] Get(string url, string accept, long max = MaxBytes)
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
                    if (ms.Length > max) throw new InvalidDataException("download larger than " + max + " bytes");
                }
                return ms.ToArray();
            }
        }
    }
}
