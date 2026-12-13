using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    public enum ServiceLevel { Vital, Defender, Delicate, Unknown }

    /// <summary>Which services may be changed. Enforced in the engine (ServiceChange), not only on the page.</summary>
    public static class ServiceRules
    {
        // Without one of these Windows does not start, sign in, get a network or install anything.
        static readonly HashSet<string> Vital = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "PlugPlay", "Power", "ProfSvc", "Schedule", "EventLog", "EventSystem", "SystemEventsBroker",
            "BrokerInfrastructure", "CoreMessagingRegistrar", "UserManager", "gpsvc", "CryptSvc", "KeyIso", "VaultSvc", "Winmgmt", "TrustedInstaller", "msiserver",
            "BFE", "mpssvc", "Dhcp", "Dnscache", "nsi", "NlaSvc", "netprofm", "Netman", "LanmanWorkstation", "StateRepository", "AppXSvc", "camsvc", "Themes",
            "FontCache", "AudioEndpointBuilder", "Audiosrv", "DeviceInstall", "DsmSvc", "ShellHWDetection", "SgrmBroker", "Appinfo", "sppsvc", "WdiServiceHost",
            "WdiSystemHost", "TextInputManagementService", "DispBrokerDesktopSvc", "Wcmsvc", "StorSvc", "VSS", "swprv", "vds", "tiledatamodelsvc", "CaptureService",
            "webthreatdefsvc", "UdkUserSvc", "WpnUserService", "cbdhsvc", "CredentialEnrollmentManagerUserSvc",
        };

        static readonly HashSet<string> Defender = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "WinDefend", "WdNisSvc", "WdNisDrv", "WdFilter", "WdBoot", "Sense", "SecurityHealthService", "wscsvc", "MDCoreSvc", "webthreatdefusersvc" };

        static LocalizedText L(string es, string en) => new LocalizedText { Es = es, En = en };

        // What stops working; our own words.
        static readonly Dictionary<string, LocalizedText> Delicate = new Dictionary<string, LocalizedText>(StringComparer.OrdinalIgnoreCase)
        {
            ["NgcSvc"] = L("Sin él no puedes entrar con PIN ni con Windows Hello.", "Without it you cannot sign in with a PIN or Windows Hello."),
            ["NgcCtnrSvc"] = L("Sin él no puedes entrar con PIN ni con Windows Hello.", "Without it you cannot sign in with a PIN or Windows Hello."),
            ["WbioSrvc"] = L("Deja de funcionar la huella y el reconocimiento facial.", "Fingerprint and face sign-in stop working."),
            ["hidserv"] = L("Pueden dejar de responder las teclas de volumen y multimedia, y algunos touchpads.", "Volume and media keys, and some touchpads, may stop working."),
            ["TabletInputService"] = L("Puede dejar de funcionar escribir en el menú Inicio y en las apps.", "Typing in Start and in apps may stop working."),
            ["DeviceAssociationService"] = L("No podrás emparejar mandos, auriculares ni otros dispositivos.", "You will not be able to pair controllers, headphones or other devices."),
            ["bthserv"] = L("Se apaga el Bluetooth: mandos, auriculares, teclados y ratones.", "Bluetooth turns off: controllers, headphones, keyboards and mice."),
            ["BTAGService"] = L("Los auriculares Bluetooth se quedan sin micrófono.", "Bluetooth headsets lose their microphone."),
            ["BthAvctpSvc"] = L("Dejan de funcionar los botones de los auriculares Bluetooth.", "Buttons on Bluetooth headphones stop working."),
            ["WlanSvc"] = L("Te quedas sin Wi-Fi.", "You lose Wi-Fi."),
            ["WwanSvc"] = L("Te quedas sin datos móviles en equipos con SIM.", "You lose mobile data on devices with a SIM."),
            ["dot3svc"] = L("Puede fallar la red por cable en empresas y universidades.", "Wired networks at companies and universities may fail."),
            ["wuauserv"] = L("Windows deja de actualizarse, también los arreglos de seguridad.", "Windows stops updating, security fixes included."),
            ["UsoSvc"] = L("Windows deja de buscar e instalar actualizaciones.", "Windows stops looking for and installing updates."),
            ["BITS"] = L("Fallan las descargas de Windows Update, la Store y algunos lanzadores.", "Windows Update, Store and some launcher downloads fail."),
            ["DoSvc"] = L("Pueden fallar o ir lentas las descargas de la Store.", "Store downloads may fail or slow down."),
            ["InstallService"] = L("No podrás instalar ni actualizar apps de la Store.", "You will not be able to install or update Store apps."),
            ["ClipSVC"] = L("Las apps y los juegos comprados en la Store pueden no abrirse.", "Apps and games bought in the Store may not open."),
            ["LicenseManager"] = L("Las apps y los juegos comprados en la Store pueden no abrirse.", "Apps and games bought in the Store may not open."),
            ["wlidsvc"] = L("No podrás usar tu cuenta de Microsoft en la Store ni en Xbox.", "Your Microsoft account will not work in the Store or Xbox."),
            ["TokenBroker"] = L("Fallan los inicios de sesión de apps con cuenta de Microsoft.", "Apps that use a Microsoft account fail to sign in."),
            ["XblAuthManager"] = L("No podrás entrar en Xbox ni en juegos que usan Xbox Live.", "You will not be able to sign in to Xbox or games that use Xbox Live."),
            ["XblGameSave"] = L("Los juegos de Xbox dejan de guardar en la nube.", "Xbox games stop saving to the cloud."),
            ["XboxNetApiSvc"] = L("Fallan el chat y el multijugador de algunos juegos de Xbox.", "Chat and multiplayer fail in some Xbox games."),
            ["XboxGipSvc"] = L("Los mandos y accesorios de Xbox pueden no funcionar.", "Xbox controllers and accessories may not work."),
            ["GamingServices"] = L("No se abren los juegos de Game Pass.", "Game Pass games do not open."),
            ["GamingServicesNet"] = L("No se abren los juegos de Game Pass.", "Game Pass games do not open."),
            ["Spooler"] = L("No podrás imprimir, ni a PDF.", "You will not be able to print, not even to PDF."),
            ["WSearch"] = L("Buscar archivos será mucho más lento y Outlook puede no encontrar correos.", "File search gets much slower and Outlook may not find mail."),
            ["SysMain"] = L("Con disco duro o poca RAM, los programas tardan más en abrir.", "With a hard drive or little RAM, programs open more slowly."),
            ["WerSvc"] = L("No quedan informes de los cierres inesperados.", "Crashes leave no report behind."),
            ["W32Time"] = L("El reloj se desajusta y pueden fallar webs e inicios de sesión.", "The clock drifts, and websites and sign-ins may fail."),
            ["SENS"] = L("Pueden fallar las notificaciones de red, suspensión e inicio de sesión.", "Network, sleep and sign-in notifications may fail."),
            ["SensrSvc"] = L("El brillo automático y el giro de pantalla dejan de funcionar.", "Automatic brightness and screen rotation stop working."),
            ["SensorService"] = L("El brillo automático y el giro de pantalla dejan de funcionar.", "Automatic brightness and screen rotation stop working."),
            ["DisplayEnhancementService"] = L("Puede dejar de funcionar el control de brillo.", "The brightness control may stop working."),
            ["TermService"] = L("No podrás conectarte a este PC por Escritorio remoto.", "You will not be able to connect to this PC with Remote Desktop."),
            ["LanmanServer"] = L("Este PC deja de compartir carpetas e impresoras.", "This PC stops sharing folders and printers."),
            ["iphlpsvc"] = L("Puede fallar el multijugador de algunos juegos de Xbox.", "Multiplayer may fail in some Xbox games."),
            ["Wecsvc"] = L("Solo importa en empresas que recogen eventos de varios PC.", "Only matters at companies that collect events from several PCs."),
            ["SDRSVC"] = L("Fallan las copias de seguridad de Windows.", "Windows backups fail."),
            ["BDESVC"] = L("No podrás abrir unidades cifradas con BitLocker.", "You will not be able to open BitLocker drives."),
            ["EFS"] = L("No podrás abrir archivos cifrados con Windows.", "You will not be able to open files encrypted by Windows."),
            ["PcaSvc"] = L("Windows deja de ayudar con programas antiguos.", "Windows stops helping with old programs."),
            ["stisvc"] = L("Dejan de funcionar los escáneres y algunas cámaras.", "Scanners and some cameras stop working."),
            ["FrameServer"] = L("La cámara web deja de funcionar en muchas apps.", "The webcam stops working in many apps."),
            ["lfsvc"] = L("Las apps dejan de saber tu ubicación y la zona horaria no se ajusta sola.", "Apps lose your location and the time zone stops adjusting."),
            ["vmcompute"] = L("Dejan de funcionar WSL, Docker y el espacio aislado.", "WSL, Docker and Windows Sandbox stop working."),
            ["vmms"] = L("Dejan de funcionar las máquinas virtuales de Hyper-V.", "Hyper-V virtual machines stop working."),
            ["vgc"] = L("Valorant y otros juegos de Riot no se abren sin Vanguard.", "Valorant and other Riot games do not open without Vanguard."),
            ["EasyAntiCheat"] = L("No se abren los juegos que usan Easy Anti-Cheat.", "Games that use Easy Anti-Cheat do not open."),
            ["EasyAntiCheat_EOS"] = L("No se abren los juegos que usan Easy Anti-Cheat.", "Games that use Easy Anti-Cheat do not open."),
            ["BEService"] = L("No se abren los juegos que usan BattlEye.", "Games that use BattlEye do not open."),
            ["FACEIT"] = L("No podrás jugar en FACEIT.", "You will not be able to play on FACEIT."),
            ["NVDisplay.ContainerLocalSystem"] = L("El panel de control de NVIDIA deja de abrirse y se pierden sus ajustes.", "The NVIDIA Control Panel stops opening and its settings are lost."),
            ["DiagTrack"] = L("Windows deja de enviar datos de uso a Microsoft.", "Windows stops sending usage data to Microsoft."),
            ["dmwappushservice"] = L("Deja de funcionar la gestión del equipo por parte de una empresa.", "Management of this PC by a company stops working."),
            ["wuqisvc"] = L("Windows deja de reunir datos de uso y calidad.", "Windows stops collecting usage and quality data."),
            ["Fax"] = L("No podrás enviar ni recibir faxes.", "You will not be able to send or receive faxes."),
            ["RetailDemo"] = L("Nada en casa: solo lo usan los PC de exposición de las tiendas.", "Nothing at home: only display PCs in shops use it."),
            ["MapsBroker"] = L("Dejan de actualizarse los mapas sin conexión.", "Offline maps stop updating."),
            ["WMPNetworkSvc"] = L("El Reproductor de Windows Media deja de compartir música y vídeos en la red.", "Windows Media Player stops sharing music and videos on the network."),
            ["AJRouter"] = L("Pueden fallar algunos dispositivos antiguos del hogar conectado.", "Some old smart home devices may fail."),
            ["WalletService"] = L("Deja de funcionar la cartera de Windows.", "Windows Wallet stops working."),
            ["SEMgrSvc"] = L("Dejan de funcionar los pagos por NFC.", "NFC payments stop working."),
            ["RemoteRegistry"] = L("Otros PC de la red no podrán cambiar el registro de este.", "Other PCs on the network cannot change this one's registry."),
            ["TrkWks"] = L("Los accesos directos no encuentran los archivos que muevas de sitio.", "Shortcuts do not find files you move."),
            ["SessionEnv"] = L("No podrás conectarte a este PC por Escritorio remoto.", "You will not be able to connect to this PC with Remote Desktop."),
            ["UmRdpService"] = L("No podrás conectarte a este PC por Escritorio remoto.", "You will not be able to connect to this PC with Remote Desktop."),
            ["fdPHost"] = L("Windows deja de mostrar otros equipos y dispositivos de la red.", "Windows stops showing other PCs and devices on the network."),
            ["FDResPub"] = L("Otros equipos de la red dejan de ver este PC.", "Other PCs on the network stop seeing this one."),
            ["SensorDataService"] = L("El brillo automático y el giro de pantalla dejan de funcionar.", "Automatic brightness and screen rotation stop working."),
            ["AMD External Events Utility"] = L("Puede dejar de funcionar FreeSync.", "FreeSync may stop working."),
        };

        // The laptop makers' services control fans, special keys and charging.
        static readonly Regex Maker = new Regex("armoury|asus|rog |msi |dragon|omen|hp |hotkey|lenovo|legion|vantage|acer|predator|nitro|dell|alienware|gigabyte|aorus|razer|fan|thermal|intel.*(dptf|dynamic tuning)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly LocalizedText MakerNote = L("Pueden fallar los ventiladores, las teclas especiales o la carga: es del fabricante del equipo.",
            "Fans, special keys or charging may fail: it comes from the PC maker.");

        // "CDPUserSvc_3f2a1" -> "CDPUserSvc": per-user copies follow their template.
        static readonly Regex UserCopy = new Regex("^(.+)_[0-9a-f]{4,}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static string Template(string name) { var m = UserCopy.Match(name ?? ""); return m.Success ? m.Groups[1].Value : name; }

        public static bool IsVital(string name) => Vital.Contains(Template(name) ?? "");
        public static bool IsDefender(string name) => Defender.Contains(Template(name) ?? "");
        public static IEnumerable<string> VitalNames => Vital;

        public static ServiceLevel Level(string name, string displayName) =>
            IsVital(name) ? ServiceLevel.Vital : IsDefender(name) ? ServiceLevel.Defender : Note(name, displayName) != null ? ServiceLevel.Delicate : ServiceLevel.Unknown;

        /// <summary>What breaks; null = OpTicX does not know this service.</summary>
        public static LocalizedText Note(string name, string displayName) =>
            Delicate.TryGetValue(Template(name) ?? "", out var n) ? n : Maker.IsMatch(displayName ?? "") ? MakerNote : null;
    }

    public class ServiceItem
    {
        public string Name, DisplayName, Description;
        public string Start; // boot | system | auto | delayed-auto | manual | disabled
        public bool Running;
        public ServiceLevel Level;
    }

    public interface IServiceList { IReadOnlyList<ServiceItem> List(); }

    /// <summary>The services of this PC. Reads only.</summary>
    public class WindowsServices : IServiceList
    {
        readonly IRegistry _reg;
        public WindowsServices(IRegistry reg) { _reg = reg; }

        public IReadOnlyList<ServiceItem> List()
        {
            var all = ServiceController.GetServices();
            try { return Build(all.Select(s => Tuple.Create(s.ServiceName, s.DisplayName, IsRunning(s))), _reg); }
            finally { foreach (var s in all) s.Dispose(); }
        }

        static bool IsRunning(ServiceController s) { try { return s.Status == ServiceControllerStatus.Running; } catch (Exception) { return false; } }

        // Windows stores most descriptions as "@file.dll,-101"; one that cannot be read is left out.
        static string Describe(IRegistry reg, string name)
        {
            try
            {
                var d = reg.GetValue(Root + name, "Description") as string ?? "";
                if (!d.StartsWith("@")) return d.Trim();
                var text = new System.Text.StringBuilder(2048);
                return SHLoadIndirectString(d, text, text.Capacity, IntPtr.Zero) == 0 ? text.ToString().Trim() : "";
            }
            catch (Exception) { return ""; }
        }
        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SHLoadIndirectString(string source, System.Text.StringBuilder text, int size, IntPtr reserved);

        // Per-user copies (name_xxxxx) are folded into their template when it exists.
        public static IReadOnlyList<ServiceItem> Build(IEnumerable<Tuple<string, string, bool>> services, IRegistry reg)
        {
            var list = new Dictionary<string, ServiceItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in services)
            {
                var name = s.Item1; var template = ServiceRules.Template(name);
                if (template != name && reg.GetValue(Root + template, "Start") != null) name = template;
                if (list.TryGetValue(name, out var known)) { known.Running |= s.Item3; continue; }
                string start;
                try { start = new ServiceChange(new ServiceSpec { Name = name }, reg, null).ReadCurrent(); } catch (Exception) { continue; }
                // "Name_3f2a1" in the friendly name of a copy says nothing to the user.
                var display = Regex.Replace(s.Item2 ?? name, "_[0-9a-f]{4,}$", "", RegexOptions.IgnoreCase);
                list[name] = new ServiceItem { Name = name, DisplayName = display, Description = Describe(reg, name), Start = start, Running = s.Item3, Level = ServiceRules.Level(name, display) };
            }
            return list.Values.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        const string Root = @"HKLM\SYSTEM\CurrentControlSet\Services\";
    }

    /// <summary>One service, changed by hand from the page. Saves the original with the same key the catalog uses.</summary>
    public static class ServiceSwitch
    {
        public static readonly string[] Starts = { "auto", "delayed-auto", "manual", "disabled" };

        static ServiceChange Change(string name, IRegistry reg, ICommandRunner run)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '"', '\\', '/' }) >= 0) throw new ArgumentException("Bad service name");
            return new ServiceChange(new ServiceSpec { Name = name }, reg, run);
        }

        public static void Set(TweakEngine engine, IRegistry reg, ICommandRunner run, string name, string start)
        {
            if (!Starts.Contains(start)) throw new ArgumentException("Unknown start type: " + start);
            if (ServiceRules.IsDefender(name)) throw new InvalidOperationException("Defender services are changed from the catalog: " + name);
            engine.SetValue(Change(name, reg, run), start, "services-page");
        }

        public static bool Undo(TweakEngine engine, IRegistry reg, ICommandRunner run, string name) => engine.RevertValue(Change(name, reg, run), "services-page");
        public static bool CanUndo(TweakEngine engine, string name) => engine.SavedKeys(Scope.Machine, "service:" + name).Contains("service:" + name);
    }
}
