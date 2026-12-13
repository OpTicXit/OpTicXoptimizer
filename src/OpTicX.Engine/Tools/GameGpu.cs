using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>Windows' own "graphics preference" per program (Settings, Display, Graphics): which GPU a game opens on.</summary>
    public static class GameGpu
    {
        public const string Root = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences";
        public const string KeyPrefix = "registry:" + Root + "\\";
        const string Part = "GpuPreference", Suffix = "#" + Part;

        // Same numbers as DXGI_GPU_PREFERENCE: 0 Windows decides, 1 power saving, 2 high performance.
        public static readonly string[] Choices = { "0", "1", "2" };

        public static IChange Change(string exe, IRegistry reg) => new RegistryChange(
            new RegistrySpec { Path = Root, Name = exe, Part = Part, Kind = "string", Applied = "2", Default = Values.Absent }, reg);

        // null = a key of this registry path that is not a game (the global graphics settings live next to them).
        public static IChange FromKey(string key, IRegistry reg) =>
            key.StartsWith(KeyPrefix, StringComparison.Ordinal) && key.EndsWith(Suffix, StringComparison.Ordinal)
                ? Change(key.Substring(KeyPrefix.Length, key.Length - KeyPrefix.Length - Suffix.Length), reg) : null;

        // Programs with a choice of their own; store apps (no path) are left to Windows' settings.
        public static IReadOnlyList<KeyValuePair<string, string>> List(IRegistry reg) =>
            reg.GetValueNames(Root).Where(n => n.IndexOf('\\') > 0 && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && reg.GetValue(Root, n) is string)
                .Select(n => new KeyValuePair<string, string>(n, Change(n, reg).ReadCurrent())).Where(p => p.Value != Values.Absent)
                .OrderBy(p => System.IO.Path.GetFileName(p.Key), StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
