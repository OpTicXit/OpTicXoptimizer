using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // Page files of Windows (REG_MULTI_SZ), lines joined with '|'. Never deleted: only the default ("?:\pagefile.sys" = automatic) or a saved original is written.
    public class PagingFilesChange : IChange
    {
        const string Path = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        const string Name = "PagingFiles";
        readonly IRegistry _reg;

        public PagingFilesChange(IRegistry reg) { _reg = reg; }

        public string Key { get { return "registry:" + Path + "|" + Name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return DefaultValue; } }
        public string DefaultValue { get { return @"?:\pagefile.sys"; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var v = _reg.GetValue(Path, Name);
            if (v is string[] lines) return string.Join("|", lines);
            return v as string ?? "";
        }

        public void Write(string value) { _reg.SetValue(Path, Name, value.Split('|'), RegistryValueKind.MultiString); }
    }
}
