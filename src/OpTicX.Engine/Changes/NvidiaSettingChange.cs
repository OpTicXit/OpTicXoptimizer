using System;
using System.Collections.Generic;
using System.Globalization;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // One global setting of the NVIDIA driver. The names and numbers are NVIDIA's (NvApiDriverSettings.h).
    public class NvidiaSettingChange : IChange
    {
        // Applied value worked out on each PC: three frames below what the screen can show.
        public const string BelowHz = "display-hz-3";
        public static readonly IReadOnlyDictionary<string, uint> Ids = new Dictionary<string, uint>
        {
            ["PREFERRED_PSTATE"] = 0x1057EB71, ["PRERENDERLIMIT"] = 0x007BA09E, ["FRL_FPS"] = 0x10835002, ["VSYNCMODE"] = 0x00A879CF,
            ["QUALITY_ENHANCEMENTS"] = 0x00CE2691, ["PS_SHADERDISKCACHE_MAX_SIZE"] = 0x00AC8497, ["OGL_THREAD_CONTROL"] = 0x20C1221E, ["REFRESH_RATE_OVERRIDE"] = 0x0064B541,
            ["ANISO_MODE_LEVEL"] = 0x101E61A9, ["ANISO_MODE_SELECTOR"] = 0x10D2BB16, ["PS_TEXFILTER_ANISO_OPTS2"] = 0x00E73211, ["PS_TEXFILTER_BILINEAR_IN_ANISO"] = 0x0084CD70,
            ["PS_TEXFILTER_DISABLE_TRILIN_SLOPE"] = 0x002ECAF2, ["PS_TEXFILTER_NO_NEG_LODBIAS"] = 0x0019BB68, ["FXAA_ENABLE"] = 0x1074C972, ["AO_MODE"] = 0x00667329,
            ["PS_SHADERDISKCACHE"] = 0x00198FFF, ["ANSEL_ALLOW"] = 0x1035DB89,
        };

        readonly INvidiaDriver _driver;
        readonly string _name, _applied;

        public NvidiaSettingChange(NvidiaSettingSpec spec, INvidiaDriver driver, string applied) { _name = spec.Name; _applied = applied; _driver = driver; }

        public string Key { get { return "nvidia:" + _name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _applied; } }
        public string DefaultValue { get { return Values.Absent; } }
        public bool TargetExists() { return _driver != null && _driver.Available; }
        public string ReadCurrent() { var v = _driver.Get(Ids[_name]); return v == null ? Values.Absent : v.Value.ToString(CultureInfo.InvariantCulture); }
        public void Write(string value) { _driver.Set(Ids[_name], value == Values.Absent ? (uint?)null : uint.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture)); }
    }
}
