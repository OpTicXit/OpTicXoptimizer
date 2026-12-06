using System;
using System.Collections.Generic;
using System.Linq;

namespace OpTicX.Engine.Drivers
{
    public enum VersionVerdict
    {
        Only,            // no other version of this driver on the PC
        InUseNewest,     // in use and the newest: keep it, the older ones can go
        InUseNewerSaved, // in use, but a newer one is saved that Windows does not use
        SameAsInUse,     // not in use, same version as the one in use: a duplicate copy
        OlderThanInUse,  // not in use and older than the one in use: can be removed
        NewerThanInUse,  // not in use but newer than the one in use: keep it if you may go back to it
        NotComparable,   // versions unreadable
    }

    public class VersionComparison
    {
        public VersionVerdict Verdict;
        public List<DriverEntry> Others = new List<DriverEntry>(); // same driver (same original .inf and provider), newest first
        public DriverEntry InUse;  // the copy Windows uses, when it is another one
        public DriverEntry Newest; // newest of all copies
    }

    // Compares one driver with the other copies of the same driver (same original .inf and provider) in the driver store.
    public static class DriverVersionCompare
    {
        public static VersionComparison Compare(DriverEntry e, IEnumerable<DriverEntry> all)
        {
            var r = new VersionComparison();
            if (string.IsNullOrEmpty(e.OriginalInf)) return r; // Only
            var same = all.Where(o => !ReferenceEquals(o, e)
                    && string.Equals(o.OriginalInf, e.OriginalInf, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(o.Provider ?? "", e.Provider ?? "", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(o.PackageId, e.PackageId, StringComparison.OrdinalIgnoreCase))
                .GroupBy(o => o.PackageId ?? o.PublishedName ?? o.VersionText).Select(g => g.First()) // one row per package
                .ToList();
            r.Others = same.OrderByDescending(o => V(o)).ThenByDescending(o => o.Date).ToList();
            if (r.Others.Count == 0) return r;
            var everyone = same.Concat(new[] { e }).ToList();
            if (everyone.Any(o => V(o) == null)) { r.Verdict = VersionVerdict.NotComparable; return r; }
            r.Newest = everyone.OrderByDescending(o => V(o)).ThenByDescending(o => o.Date).First();
            var used = e.Status == DriverStatus.InUse;
            if (used)
            {
                r.Verdict = V(r.Newest) > V(e) ? VersionVerdict.InUseNewerSaved : VersionVerdict.InUseNewest;
                return r;
            }
            r.InUse = same.Where(o => o.Status == DriverStatus.InUse).OrderByDescending(o => V(o)).FirstOrDefault();
            if (r.InUse == null) { r.Verdict = VersionVerdict.NotComparable; return r; }
            r.Verdict = V(e) > V(r.InUse) ? VersionVerdict.NewerThanInUse : V(e) == V(r.InUse) ? VersionVerdict.SameAsInUse : VersionVerdict.OlderThanInUse;
            return r;
        }

        static Version V(DriverEntry d) => Version.TryParse(d.VersionText ?? "", out var v) ? v : null;
    }
}
