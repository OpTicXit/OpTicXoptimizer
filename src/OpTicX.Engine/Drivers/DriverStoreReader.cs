using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Drivers
{
    public class DriverStoreReader
    {
        const string PackagesKey = @"HKLM\SYSTEM\DriverDatabase\DriverPackages";
        const string ClassKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Class";
        static readonly Regex Oem = new Regex(@"\Aoem[0-9]{1,5}\.inf\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex FourDigits = new Regex(@"^\d{4}$");
        readonly IRegistry _reg;

        public DriverStoreReader(IRegistry reg) { _reg = reg; }

        string Str(string path, string name) { return _reg.GetValue(path, name) as string; }

        IReadOnlyList<string> Subs(string path)
        {
            try { return _reg.GetSubKeyNames(path); } catch (Exception) { return new string[0]; }
        }

        public IReadOnlyList<DriverPackage> ReadPackages()
        {
            var list = new List<DriverPackage>();
            foreach (var id in Subs(PackagesKey))
            {
                try
                {
                    var p = PackagesKey + "\\" + id;
                    var def = Str(p, "");
                    var pkg = new DriverPackage
                    {
                        Id = id,
                        PublishedName = def != null && Oem.IsMatch(def) ? def : null,
                        OriginalInf = Str(p, "InfName"),
                        Provider = Str(p, "Provider")
                    };
                    if (DriverVersionBlob.TryParse(_reg.GetValue(p, "Version") as byte[], out var cls, out var date, out var ver))
                    { pkg.ClassGuid = cls; pkg.Date = date; pkg.Version = ver; }
                    list.Add(pkg);
                }
                catch (Exception) { }
            }
            return list;
        }

        public IReadOnlyList<DriverDevice> ReadDevices()
        {
            var list = new List<DriverDevice>();
            foreach (var g in Subs(ClassKey))
            {
                Guid guid;
                if (!Guid.TryParse(g, out guid)) continue;
                foreach (var n in Subs(ClassKey + "\\" + g))
                {
                    if (!FourDigits.IsMatch(n)) continue;
                    try
                    {
                        var k = ClassKey + "\\" + g + "\\" + n;
                        var inf = Str(k, "InfPath");
                        if (string.IsNullOrEmpty(inf)) continue;
                        DateTime? date = null;
                        DateTime d;
                        if (DateTime.TryParseExact(Str(k, "DriverDate"), "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) date = d;
                        list.Add(new DriverDevice
                        {
                            Key = k, ClassGuid = guid, InfPath = inf, Date = date,
                            Description = Str(k, "DriverDesc"), Provider = Str(k, "ProviderName"), Version = Str(k, "DriverVersion")
                        });
                    }
                    catch (Exception) { }
                }
            }
            return list;
        }

        public IReadOnlyDictionary<Guid, string> ReadClassNames()
        {
            var map = new Dictionary<Guid, string>();
            foreach (var g in Subs(ClassKey))
            {
                Guid guid;
                if (!Guid.TryParse(g, out guid)) continue;
                try
                {
                    var p = ClassKey + "\\" + g;
                    var name = Str(p, "");
                    if (string.IsNullOrEmpty(name)) name = Str(p, "Class");
                    if (!string.IsNullOrEmpty(name)) map[guid] = name;
                }
                catch (Exception) { }
            }
            return map;
        }
    }
}
