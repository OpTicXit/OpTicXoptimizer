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
            ["AO_MODE_ACTIVE"] = 0x00664339, ["AA_MODE_GAMMACORRECTION"] = 0x107D639D, ["AA_MODE_REPLAY"] = 0x10D48A85, ["MAXWELL_B_SAMPLE_INTERLEAVE"] = 0x0098C1AC,
            ["NGX_DLSS_SR_OVERRIDE"] = 0x10E41E01, ["NGX_DLSS_SR_OVERRIDE_RENDER_PRESET_SELECTION"] = 0x10E41DF3, ["NGX_DLSS_SR_MODE"] = 0x10AFB768,
            ["NGX_DLSS_RR_OVERRIDE"] = 0x10E41E02, ["NGX_DLSS_RR_OVERRIDE_RENDER_PRESET_SELECTION"] = 0x10E41DF7, ["NGX_DLSS_RR_MODE"] = 0x10BD9423,
            ["NGX_DLSS_FG_OVERRIDE"] = 0x10E41E03, ["NGX_DLSSG_MODE"] = 0x10308298, ["NGX_DLSSG_MULTI_FRAME_COUNT"] = 0x104D6667,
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
