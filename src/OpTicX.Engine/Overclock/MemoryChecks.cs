using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Overclock
{
    public enum MemoryCheck { PagingDisabled, PagingFixedSmall, CompressionOff }

    public static class MemoryChecks
    {
        static readonly Regex Fixed = new Regex(@"\A[A-Za-z?]:\\[^ ]+ ([0-9]{1,9}) ([0-9]{1,9})\z", RegexOptions.CultureInvariant);

        // Only for PCs with 8 GB of RAM or less. pagingFiles = lines joined with '|'; compression = "True"/"False"/null.
        public static List<MemoryCheck> Find(long totalRamBytes, string pagingFiles, string compression)
        {
            var found = new List<MemoryCheck>();
            if (totalRamBytes <= 0 || Math.Round(totalRamBytes / 1073741824.0) > 8) return found;
            if (string.IsNullOrWhiteSpace(pagingFiles)) found.Add(MemoryCheck.PagingDisabled);
            else
                foreach (var line in pagingFiles.Split('|'))
                {
                    var m = Fixed.Match(line.Trim());
                    if (!m.Success) continue;
                    var max = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (max > 0 && max < 4096) { found.Add(MemoryCheck.PagingFixedSmall); break; }
                }
            if (compression == "False") found.Add(MemoryCheck.CompressionOff);
            return found;
        }
    }
}
