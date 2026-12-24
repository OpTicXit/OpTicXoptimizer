using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>
    /// Windows' own per-game presentation options (Settings, Display, Graphics, each program): the flip-model
    /// "optimizations for windowed games" and variable refresh rate, set per .exe. It is the no-injection,
    /// fully-undoable part of a frame-latency optimizer: OpTicX never enters the game process, so it keeps the
    /// "change settings, undo them" model and does not give an anti-cheat anything to flag. The queued-frame limit
    /// (NVIDIA low latency, AMD Anti-Lag) stays in the global driver options; this only sets the Windows per-game flags.
    /// It shares the UserGpuPreferences key with <see cref="GameGpu"/>, but its own value names, so the two never collide.
    /// </summary>
    public static class GameLatency
    {
        public const string Root = GameGpu.Root; // HKCU\...\DirectX\UserGpuPreferences
        public const string KeyPrefix = "registry:" + Root + "\\";
        public const string Flip = "SwapEffectUpgradeEnable", Vrr = "VRROptimizeEnable";

        // flip = windowed optimizations only; both = also variable refresh. "off" (in the view) removes the game.
        public static readonly string[] Choices = { "flip", "both" };

        public static IChange Change(string exe, string part, IRegistry reg) => new RegistryChange(
            new RegistrySpec { Path = Root, Name = exe, Part = part, Kind = "string", Applied = "1", Default = Values.Absent }, reg);

        static string Read(string exe, string part, IRegistry reg) => Change(exe, part, reg).ReadCurrent();

        // null = a key of this registry path that is not one of ours (the GPU preference and the global settings live next to them).
        public static IChange FromKey(string key, IRegistry reg)
        {
            if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal)) return null;
            foreach (var part in new[] { Flip, Vrr })
            {
                var suffix = "#" + part;
                if (!key.EndsWith(suffix, StringComparison.Ordinal)) continue;
                var exe = key.Substring(KeyPrefix.Length, key.Length - KeyPrefix.Length - suffix.Length);
                // These parts also live on the global DirectXUserGlobalSettings value (the windowed-games option): only a per-exe path is ours.
                if (exe.IndexOf('\\') > 0 && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return Change(exe, part, reg);
            }
            return null;
        }

        /// <summary>Games the user turned this on for: exe -> "flip" or "both". The flip flag is what marks a game as ours.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> List(IRegistry reg) =>
            reg.GetValueNames(Root).Where(n => n.IndexOf('\\') > 0 && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && reg.GetValue(Root, n) is string)
                .Where(n => Read(n, Flip, reg) == "1")
                .Select(n => new KeyValuePair<string, string>(n, Read(n, Vrr, reg) == "1" ? "both" : "flip"))
                .OrderBy(p => System.IO.Path.GetFileName(p.Key), StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
