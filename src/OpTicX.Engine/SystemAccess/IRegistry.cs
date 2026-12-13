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
        // Deletes the key and its subkeys; does nothing when it does not exist.
        void DeleteKey(string fullPath);
        // Names of the direct subkeys; empty when the key does not exist.
        System.Collections.Generic.IReadOnlyList<string> GetSubKeyNames(string fullPath);
        // Names of the key's values; empty when the key does not exist.
        System.Collections.Generic.IReadOnlyList<string> GetValueNames(string fullPath);
    }
}
