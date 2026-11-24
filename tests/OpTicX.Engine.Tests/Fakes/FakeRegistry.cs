using System.Collections.Generic;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeRegistry : IRegistry
    {
        public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public readonly Dictionary<string, RegistryValueKind> Kinds = new Dictionary<string, RegistryValueKind>();
        public static string K(string path, string name) { return path + "|" + name; }

        public object GetValue(string fullPath, string name)
        { object v; return Values.TryGetValue(K(fullPath, name), out v) ? v : null; }

        public RegistryValueKind? GetValueKind(string fullPath, string name)
        { RegistryValueKind k; return Kinds.TryGetValue(K(fullPath, name), out k) ? k : (RegistryValueKind?)null; }

        public void SetValue(string fullPath, string name, object value, RegistryValueKind kind)
        { Values[K(fullPath, name)] = value; Kinds[K(fullPath, name)] = kind; }

        public void DeleteValue(string fullPath, string name)
        { Values.Remove(K(fullPath, name)); Kinds.Remove(K(fullPath, name)); }
    }
}
