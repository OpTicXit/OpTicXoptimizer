using System;
using System.Collections.Generic;
using OpTicX.Engine.Catalog;

namespace OpTicX.Engine.Tools
{
    /// <summary>What a well-known background program is and the clean way to stop it: ending it lasts until it opens again.</summary>
    public static class ProcessAdvice
    {
        static LocalizedText L(string es, string en) => new LocalizedText { Es = es, En = en };
        static readonly LocalizedText
            Edge = L("En el Catálogo, busca «Edge»: hay opciones para dormir pestañas y no dejarlo en segundo plano.", "In the Catalog, search for \"Edge\": there are options to put tabs to sleep and not leave it in the background."),
            Overlay = L("Superposición de NVIDIA. Apágala en la app NVIDIA, Ajustes, si no grabas ni usas Alt+Z.", "NVIDIA overlay. Turn it off in the NVIDIA app, Settings, if you don't record or use Alt+Z."),
            Startup = L("En Debloat, Programas de inicio, puedes evitar que se abra con Windows.", "In Debloat, Startup programs, you can stop it opening with Windows."),
            Omen = L("Programa del fabricante. Si no usas su control de luces o ventiladores, desinstálalo en Programas.", "Manufacturer's program. If you don't use its lighting or fan control, uninstall it in Programs.");

        static readonly Dictionary<string, LocalizedText> Known = new Dictionary<string, LocalizedText>(StringComparer.OrdinalIgnoreCase)
        {
            ["msedge"] = Edge, ["NVIDIA Overlay"] = Overlay, ["nvcontainer"] = Overlay, ["nvsphelper64"] = Overlay,
            ["msedgewebview2"] = L("Motor web que usan otras apps, como Widgets o Teams. Se cierra al cerrar la app que lo usa.", "Web engine other apps use, such as Widgets or Teams. It closes with the app that uses it."),
            ["chrome"] = L("Cierra pestañas o activa el ahorro de memoria de Chrome en el Catálogo.", "Close tabs or turn on Chrome's memory saver in the Catalog."),
            ["Discord"] = Startup, ["steamwebhelper"] = Startup, ["steam"] = Startup, ["EpicGamesLauncher"] = Startup, ["Spotify"] = Startup, ["OneDrive"] = Startup, ["ms-teams"] = Startup, ["Lightshot"] = Startup, ["EADesktop"] = Startup, ["Battle.net"] = Startup,
            ["OmenCommandCenterBackground"] = Omen, ["OmenInstallMonitor"] = Omen, ["ArmouryCrate.Service"] = Omen, ["LightingService"] = Omen, ["iCUE"] = Omen, ["MSI.CentralServer"] = Omen,
            ["PhoneExperienceHost"] = L("Enlace Móvil. Si no lo usas, quítalo en Debloat.", "Phone Link. If you don't use it, remove it in Debloat."),
            ["Widgets"] = L("Widgets de Windows. Se apagan en el Catálogo.", "Windows widgets. Turn them off in the Catalog."),
            ["CrossDeviceResume"] = L("Función Reanudar de Windows. Se apaga en el Catálogo.", "Windows' Resume feature. Turn it off in the Catalog."),
        };

        /// <summary>Null = nothing to say about it.</summary>
        public static LocalizedText For(string process) => process != null && Known.TryGetValue(process, out var t) ? t : null;
    }
}
