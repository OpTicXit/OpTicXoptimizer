using System;
using Microsoft.Win32;

namespace OpTicX.Engine.SystemAccess
{
    public class WindowsRegistry : IRegistry
    {
        static RegistryKey Base(string fullPath, out string sub)
        {
            RegistryHive hive;
            if (fullPath.StartsWith("HKLM\\", StringComparison.Ordinal)) hive = RegistryHive.LocalMachine;
            else if (fullPath.StartsWith("HKCU\\", StringComparison.Ordinal)) hive = RegistryHive.CurrentUser;
            else throw new ArgumentException("Path must start with HKLM or HKCU followed by a backslash: " + fullPath);
            sub = fullPath.Substring(5);
            return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        }

        static RegistryKey Open(string fullPath, bool write, bool create, out string sub)
        {
            using (var b = Base(fullPath, out sub))
                return create ? b.CreateSubKey(sub) : b.OpenSubKey(sub, write);
        }

        public void DeleteKey(string fullPath)
        {
            string sub;
            using (var b = Base(fullPath, out sub)) b.DeleteSubKeyTree(sub, false);
        }

        public object GetValue(string fullPath, string name)
        {
            string s;
            using (var k = Open(fullPath, false, false, out s))
                return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        public RegistryValueKind? GetValueKind(string fullPath, string name)
        {
            string s;
            using (var k = Open(fullPath, false, false, out s))
            {
                if (k == null || k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) == null) return null; // names are case-insensitive
                return k.GetValueKind(name);
            }
        }

        public void SetValue(string fullPath, string name, object value, RegistryValueKind kind)
        {
            string s;
            using (var k = Open(fullPath, true, true, out s)) k.SetValue(name, value, kind);
        }

        public System.Collections.Generic.IReadOnlyList<string> GetSubKeyNames(string fullPath)
        {
            string s;
            using (var k = Open(fullPath, false, false, out s))
                return k == null ? new string[0] : k.GetSubKeyNames();
        }

        public System.Collections.Generic.IReadOnlyList<string> GetValueNames(string fullPath)
        {
            string s;
            using (var k = Open(fullPath, false, false, out s))
                return k == null ? new string[0] : k.GetValueNames();
        }

        public void DeleteValue(string fullPath, string name)
        {
            string s;
            using (var k = Open(fullPath, true, false, out s))
                if (k != null) k.DeleteValue(name, false);
        }
    }
}
