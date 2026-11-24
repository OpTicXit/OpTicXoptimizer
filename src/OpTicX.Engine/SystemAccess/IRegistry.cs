using Microsoft.Win32;

namespace OpTicX.Engine.SystemAccess
{
    public interface IRegistry
    {
        // fullPath starts with HKLM\ or HKCU\. Returns null when missing.
        object GetValue(string fullPath, string name);
        // null when the key or value is missing.
        RegistryValueKind? GetValueKind(string fullPath, string name);
        void SetValue(string fullPath, string name, object value, RegistryValueKind kind);
        void DeleteValue(string fullPath, string name);
    }
}
