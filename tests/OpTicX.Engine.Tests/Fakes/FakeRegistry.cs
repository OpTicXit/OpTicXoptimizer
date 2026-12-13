using System.Collections.Generic;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeRegistry : IRegistry
    {
        public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public readonly Dictionary<string, RegistryValueKind> Kinds = new Dictionary<string, RegistryValueKind>();
        public readonly HashSet<string> Keys = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Denied = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        void Check(string path) { if (Denied.Contains(path)) throw new System.UnauthorizedAccessException(path); }
        public static string K(string path, string name) { return path + "|" + name; }

        public object GetValue(string fullPath, string name)
        { Check(fullPath); object v; return Values.TryGetValue(K(fullPath, name), out v) ? v : null; }

        public RegistryValueKind? GetValueKind(string fullPath, string name)
        { RegistryValueKind k; return Kinds.TryGetValue(K(fullPath, name), out k) ? k : (RegistryValueKind?)null; }

        public void SetValue(string fullPath, string name, object value, RegistryValueKind kind)
        { Values[K(fullPath, name)] = value; Kinds[K(fullPath, name)] = kind; }

        public IReadOnlyList<string> GetSubKeyNames(string fullPath)
        {
            Check(fullPath);
            var prefix = fullPath + "\\";
            var paths = new List<string>(Keys);
            foreach (var k in Values.Keys) paths.Add(k.Substring(0, k.IndexOf('|')));
            var names = new List<string>();
            foreach (var p in paths)
            {
                if (!p.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) continue;
                var n = p.Substring(prefix.Length).Split('\\')[0];
                if (!names.Exists(x => string.Equals(x, n, System.StringComparison.OrdinalIgnoreCase))) names.Add(n);
            }
            return names;
        }

        public IReadOnlyList<string> GetValueNames(string fullPath)
        {
            Check(fullPath);
            var names = new List<string>();
            foreach (var k in Values.Keys) if (k.StartsWith(fullPath + "|", System.StringComparison.OrdinalIgnoreCase)) names.Add(k.Substring(fullPath.Length + 1));
            return names;
        }

        public void DeleteValue(string fullPath, string name)
        { Values.Remove(K(fullPath, name)); Kinds.Remove(K(fullPath, name)); }

        public void DeleteKey(string fullPath)
        {
            System.Func<string, bool> under = p => string.Equals(p, fullPath, System.StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(fullPath + "\\", System.StringComparison.OrdinalIgnoreCase);
            foreach (var k in new List<string>(Values.Keys))
                if (under(k.Substring(0, k.IndexOf('|')))) { Values.Remove(k); Kinds.Remove(k); }
            Keys.RemoveWhere(p => under(p));
        }
    }
}
