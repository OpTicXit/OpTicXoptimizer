using System.Collections.Generic;

namespace OpTicX.Engine.Catalog
{
    public class LocalizedText { public string Es { get; set; } public string En { get; set; } }
    public class BuildRange { public int? Min { get; set; } public int? Max { get; set; } }
    public class Evidence { public string Status { get; set; } public string Notes { get; set; } }

    // dword|qword|string. Part: the value is a "name=value;" list shared with other settings, and only this name is changed.
    public class RegistrySpec { public string Path { get; set; } public string Name { get; set; } public string Part { get; set; } public string Kind { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // disabled|manual|auto|delayed-auto|boot|system
    public class ServiceSpec { public bool Optional { get; set; } public string Name { get; set; } public string Applied { get; set; } public string Default { get; set; } public bool TrustedInstaller { get; set; } }
    // enabled|disabled. A path that ends in * is every task of that folder whose name starts like that.
    public class TaskSpec { public bool Optional { get; set; } public string Path { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    public class BcdSpec { public string Element { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // balanced|high-performance|power-saver|opticx|ultimate or GUID
    public class PowerSchemeSpec { public string Applied { get; set; } public string Default { get; set; } }
    // Mode: ac|dc
    public class PowerSettingSpec { public string Subgroup { get; set; } public string Setting { get; set; } public string Mode { get; set; } public string Scheme { get; set; } public bool Optional { get; set; } public string Applied { get; set; } public string Default { get; set; } }

    // One change per Enum\<Enumerator>\*\* instance whose Service is in Services, or (ClassGuid set) whose ClassGUID matches. Target: instance (default) | driver (Control\Class\<Driver>). Kind: dword|binary|string.
    public class DeviceSpec { public string Enumerator { get; set; } public List<string> Services { get; set; } public string ClassGuid { get; set; } public string Target { get; set; } public string Subkey { get; set; } public string Name { get; set; } public string Kind { get; set; } public string Applied { get; set; } public string Default { get; set; } public bool OnlyIfPresent { get; set; } }

    // One change per Control\Power\PowerSettings\<subgroup>\<setting> key; applied must be "visible".
    public class PowerAttributesSpec { public string Applied { get; set; } }

    // present|absent; applied absent removes the app for the current user.
    public class AppxSpec { public string Package { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // present|absent; applied present adds the path to Defender exclusions.
    public class DefenderExclusionSpec { public string Path { get; set; } public string Applied { get; set; } public string Default { get; set; } }

    // enabled|disabled; runs dism /Set-ReservedStorageState.
    public class ReservedStorageSpec { public string Applied { get; set; } public string Default { get; set; } }
    // enabled|disabled; a Windows optional feature by its DISM name, turned off without removing its files.
    public class OptionalFeatureSpec { public string Name { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // A feature Windows ships and turns on little by little, by its number. Update (yyyy-MM) and Revision: the Windows update that brings it to builds 26100 and later.
    public class FeatureSpec { public uint Id { get; set; } public string Update { get; set; } public int Revision { get; set; } }
    // The Windows update (yyyy-MM) that brings what an info entry explains, and the first build with it.
    public class UpdateSpec { public string Month { get; set; } public int Build { get; set; } public int Revision { get; set; } }
    // For info entries about some processors: patterns over the name Windows gives it, or Hybrid = with fast and efficiency cores.
    public class CpuSpec { public string Fits { get; set; } public string Limited { get; set; } public bool Hybrid { get; set; } }
    // on|off; Name is the program's entry in the startup list (Run value or shortcut name).
    public class StartupItemSpec { public string Name { get; set; } public string Applied { get; set; } public string Default { get; set; } }

    // Disables/enables every present device whose HardwareID contains one of these substrings (pnputil).
    public class PnpDeviceSpec { public List<string> HardwareIds { get; set; } }
    // One registry value under every Tcpip interface key that has an address.
    public class TcpipInterfaceSpec { public string Name { get; set; } public string Kind { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // Windows' own TCP settings: AutoTuningLevelLocal|EcnCapability|Timestamps|ReceiveSegmentCoalescing (values as PowerShell names them).
    public class TcpGlobalSpec { public string Name { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // A Windows memory feature (PageCombining), True or False.
    public class MmagentSpec { public string Name { get; set; } public string Applied { get; set; } public string Default { get; set; } }
    // One global setting of the NVIDIA driver; Applied is a number or «display-hz-3». Undo goes to what was there.
    public class NvidiaSettingSpec { public string Name { get; set; } public string Applied { get; set; } }
    // Hardware acceleration inside Discord; applied must be "off".
    public class DiscordAccelerationSpec { public string Applied { get; set; } }
    // IPv4 DNS servers, in order, set on every connected interface.
    public class DnsSpec { public List<string> Servers { get; set; } }

    // Exactly one member is non-null.
    public class ChangeSpec
    {
        public RegistrySpec Registry { get; set; }
        public ServiceSpec Service { get; set; }
        public TaskSpec Task { get; set; }
        public BcdSpec Bcd { get; set; }
        public PowerSchemeSpec PowerScheme { get; set; }
        public PowerSettingSpec PowerSetting { get; set; }
        public DeviceSpec Device { get; set; }
        public PowerAttributesSpec PowerAttributes { get; set; }
        public AppxSpec Appx { get; set; }
        public DefenderExclusionSpec DefenderExclusion { get; set; }
        public ReservedStorageSpec ReservedStorage { get; set; }
        public OptionalFeatureSpec OptionalFeature { get; set; }
        public FeatureSpec Feature { get; set; }
        public StartupItemSpec StartupItem { get; set; }
        public PnpDeviceSpec PnpDevice { get; set; }
        public TcpipInterfaceSpec TcpipInterface { get; set; }
        public TcpGlobalSpec TcpGlobal { get; set; }
        public MmagentSpec Mmagent { get; set; }
        public NvidiaSettingSpec NvidiaSetting { get; set; }
        public DiscordAccelerationSpec DiscordAcceleration { get; set; }
        public DnsSpec Dns { get; set; }
    }

    public class TweakDefinition
    {
        public string Id { get; set; }
        public string Group { get; set; }
        public string Category { get; set; }
        // Version that added it ("0.7"); null for older entries.
        public string Since { get; set; }
        public List<string> Profiles { get; set; }
        // Offered because other optimizers do, without proof that it helps: shown with a tag and never in a profile.
        public bool Experimental { get; set; }
        // Only one tweak with the same word can be on: turning one on undoes the others first.
        public string Exclusive { get; set; }
        public string Risk { get; set; }
        // In the profile but unchecked in the review (spec 5.4).
        public bool OptIn { get; set; }
        public BuildRange Windows { get; set; }
        public UpdateSpec Update { get; set; }
        public CpuSpec Cpu { get; set; }
        public List<string> Conditions { get; set; }
        public LocalizedText Name { get; set; }
        public LocalizedText Does { get; set; }
        public LocalizedText Benefit { get; set; }
        public LocalizedText Tradeoff { get; set; }
        // Runs hotter: shown as a tag on the card.
        public bool Heat { get; set; }
        // toggle|action|info (info: explanation only, nothing to switch)
        public string Type { get; set; }
        public List<ChangeSpec> Changes { get; set; }
        public Evidence Evidence { get; set; }
        public List<string> Sources { get; set; }
    }

    public class Catalog { public List<TweakDefinition> Tweaks { get; set; } = new List<TweakDefinition>(); }
}
