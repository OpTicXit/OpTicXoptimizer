using System.Collections.Generic;
using OpTicX.Engine.Install;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeShortcuts : IShortcuts
    {
        public readonly Dictionary<string, string> Links = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase); // lnk -> target
        public void Create(string lnkPath, string targetExe, string description) { Links[lnkPath] = targetExe; }
        public void Delete(string lnkPath) { Links.Remove(lnkPath); }
    }
}
