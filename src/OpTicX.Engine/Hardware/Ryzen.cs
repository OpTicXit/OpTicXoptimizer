using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    /// <summary>What an AMD Ryzen processor needs from Windows. Only reads; what can be changed is in <see cref="VCache"/>.</summary>
    public class RyzenState
    {
        public string Chipset;          // version of AMD's chipset package; "" = installed, version unknown; null = not found
        public bool CacheDriver;        // AMD's 3D V-Cache driver is there
        public bool GameBar, GameMode, Balanced;

        const string Uninstall = @"\Microsoft\Windows\CurrentVersion\Uninstall", Plans = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";
        const string Packages = @"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

        public static bool Is(string cpu) => Regex.IsMatch(cpu ?? "", @"\bAMD Ryzen\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Two core blocks and only one has the big cache: the ones where it matters where a game runs. The 9950X3D2 has it in both.</summary>
        public static bool TwoBlocks(string cpu) => Regex.IsMatch(cpu ?? "", @"\b(7900X3D|7950X3D|9900X3D|9950X3D|7945HX3D|9955HX3D)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static RyzenState Read(IRegistry reg)
        {
            var s = new RyzenState();
            foreach (var root in new[] { @"HKLM\SOFTWARE" + Uninstall, @"HKLM\SOFTWARE\WOW6432Node" + Uninstall })
                foreach (var k in Names(reg, root))
                {
                    var name = Value(reg, root + "\\" + k, "DisplayName") as string;
                    if (name == null || !Regex.IsMatch(name, @"^AMD[_ ]Chipset", RegexOptions.IgnoreCase)) continue;
                    var version = Value(reg, root + "\\" + k, "DisplayVersion") as string ?? "";
                    if (string.IsNullOrEmpty(s.Chipset)) s.Chipset = version;
                }
            s.CacheDriver = Value(reg, VCache.Service, "Start") is int start && start != 4;
            s.GameBar = Names(reg, Packages).Any(p => p.StartsWith("Microsoft.XboxGamingOverlay_", StringComparison.OrdinalIgnoreCase));
            s.GameMode = !(Value(reg, @"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled") is int on) || on != 0; // on unless someone turned it off
            s.Balanced = string.Equals(Value(reg, Plans, "ActivePowerScheme") as string, "381b4222-f694-41f0-9685-ff5bb260df2e", StringComparison.OrdinalIgnoreCase);
            return s;
        }

        /// <summary>AMD Ryzen Master is installed.</summary>
        public static bool HasMaster(IRegistry reg) => new[] { @"HKLM\SOFTWARE" + Uninstall, @"HKLM\SOFTWARE\WOW6432Node" + Uninstall }
            .Any(root => Names(reg, root).Any(k => (Value(reg, root + "\\" + k, "DisplayName") as string)?.StartsWith("AMD Ryzen Master", StringComparison.OrdinalIgnoreCase) == true));

        static object Value(IRegistry reg, string path, string name) { try { return reg.GetValue(path, name); } catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException) { return null; } }
        static IReadOnlyList<string> Names(IRegistry reg, string path) { try { return reg.GetSubKeyNames(path); } catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException) { return new string[0]; } }
    }

    /// <summary>Which core block AMD's 3D V-Cache driver prefers: in general and for each game. 0 = the fast one, 1 = the one with the big cache.</summary>
    public static class VCache
    {
        public const string Service = @"HKLM\SYSTEM\CurrentControlSet\Services\amd3dvcache";
        const string Root = Service + @"\Preferences", Apps = Root + @"\App\", KeyPrefix = "registry:" + Root + "\\", Source = "v-cache";

        static IChange Change(string path, string name, string kind, IRegistry reg) => new RegistryChange(new RegistrySpec { Path = path, Name = name, Kind = kind, Applied = "1", Default = Values.Absent }, reg);
        static IChange General(IRegistry reg) => Change(Root, "DefaultType", "dword", reg);
        static IChange Type(string game, IRegistry reg) => Change(Apps + game, "Type", "dword", reg);
        static IChange File(string game, IRegistry reg) => Change(Apps + game, "EndsWith", "string", reg);

        /// <summary>"auto" = as AMD left it.</summary>
        public static string Get(TweakEngine engine, IRegistry reg) { var c = General(reg); return engine.TryGetSaved(c, out _) ? c.ReadCurrent() : "auto"; }
        public static void Set(TweakEngine engine, IRegistry reg, string value)
        {
            if (value == "auto") engine.RevertValue(General(reg), Source); else engine.SetValue(General(reg), value, Source);
        }

        /// <summary>The games added here, with their choice.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> Games(TweakEngine engine, IRegistry reg) =>
            engine.SavedKeys(Scope.Machine, "registry:" + Apps).Select(k => k.Substring(("registry:" + Apps).Length)).Where(k => k.EndsWith("\\Type", StringComparison.Ordinal))
                .Select(k => k.Substring(0, k.Length - 5)).Distinct(StringComparer.OrdinalIgnoreCase).Select(g => new KeyValuePair<string, string>(g, Type(g, reg).ReadCurrent()))
                .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>exe: the game's program, with or without its folder.</summary>
        public static void SetGame(TweakEngine engine, IRegistry reg, string exe, string value)
        {
            var name = Path.GetFileName(exe);
            engine.SetValue(File(name, reg), name, Source);
            engine.SetValue(Type(name, reg), value, Source);
        }

        public static void RemoveGame(TweakEngine engine, IRegistry reg, string name)
        {
            engine.RevertValue(Type(name, reg), Source); engine.RevertValue(File(name, reg), Source);
            var key = Apps + name;
            if (reg.GetValueNames(key).Count == 0 && reg.GetSubKeyNames(key).Count == 0) reg.DeleteKey(key);
        }

        public static void RevertAll(TweakEngine engine, IRegistry reg, Action<string, Exception> failed)
        {
            foreach (var g in Games(engine, reg)) try { RemoveGame(engine, reg, g.Key); } catch (Exception e) { failed("v-cache " + g.Key, e); }
            foreach (var k in engine.SavedKeys(Scope.Machine, KeyPrefix))
                try { var at = k.LastIndexOf('\\'); var name = k.Substring(at + 1); engine.RevertValue(Change(k.Substring(9, at - 9), name, name == "EndsWith" ? "string" : "dword", reg), Source); }
                catch (Exception e) { failed("v-cache", e); }
        }
    }
}
