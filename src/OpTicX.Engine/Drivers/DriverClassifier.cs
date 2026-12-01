using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Drivers
{
    public static class DriverClassifier
    {
        static readonly Regex Oem = new Regex(@"\Aoem[0-9]{1,5}\.inf\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static readonly IReadOnlyCollection<Guid> HiddenUseClasses = new[]
        {
            new Guid("e2f84ce7-8efa-411c-aa69-97454ca4cb57"), // Extension
            new Guid("5c4c3332-344d-483c-8739-259e934c9cc8"), // SoftwareComponent
            new Guid("4d36e979-e325-11ce-bfc1-08002be10318"), // Printer
            new Guid("1ed2bbf9-11f0-4084-b21f-ad83a8e6dcdc"), // PrintQueue
        };

        public static IReadOnlyList<DriverEntry> Classify(IReadOnlyList<DriverPackage> packages, IReadOnlyList<DriverDevice> devices)
        {
            var result = new List<DriverEntry>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var d in devices)
            {
                bool oem = d.InfPath != null && Oem.IsMatch(d.InfPath);
                if (oem) used.Add(d.InfPath);
                var pkg = oem ? packages.FirstOrDefault(p => string.Equals(p.PublishedName, d.InfPath, StringComparison.OrdinalIgnoreCase)) : null;
                result.Add(new DriverEntry
                {
                    Name = d.Description,
                    Provider = d.Provider,
                    ClassGuid = d.ClassGuid,
                    VersionText = d.Version,
                    Date = d.Date,
                    Status = oem ? DriverStatus.InUse : DriverStatus.Windows,
                    PublishedName = oem ? d.InfPath : null,
                    OriginalInf = pkg?.OriginalInf,
                    PackageId = pkg?.Id,
                    IsDevice = true,
                });
            }

            foreach (var p in packages)
            {
                if (!p.IsThirdParty || used.Contains(p.PublishedName)) continue;
                bool old = packages.Any(o => !ReferenceEquals(o, p) && IsGreater(o, p));
                bool hidden = HiddenUseClasses.Contains(p.ClassGuid);
                result.Add(new DriverEntry
                {
                    Name = p.OriginalInf,
                    Provider = p.Provider,
                    ClassGuid = p.ClassGuid,
                    VersionText = p.Version?.ToString(),
                    Date = p.Date,
                    Status = old ? DriverStatus.OldVersion : DriverStatus.Unused,
                    CanMark = old || !hidden,
                    CannotTellUse = !old && hidden,
                    PublishedName = p.PublishedName,
                    OriginalInf = p.OriginalInf,
                    PackageId = p.Id,
                });
            }
            return result;
        }

        // True when o is the same INF as p and newer (version, then date).
        static bool IsGreater(DriverPackage o, DriverPackage p)
        {
            if (!string.Equals(o.OriginalInf, p.OriginalInf, StringComparison.OrdinalIgnoreCase)) return false;
            if (o.Version == null || p.Version == null) return false;
            int c = o.Version.CompareTo(p.Version);
            if (c != 0) return c > 0;
            return o.Date.HasValue && (!p.Date.HasValue || o.Date.Value > p.Date.Value);
        }
    }
}
