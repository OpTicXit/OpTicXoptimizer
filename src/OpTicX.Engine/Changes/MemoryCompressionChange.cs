using System;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // Windows memory compression (MMAgent), via PowerShell. Reads are never cached so the value is fresh.
    public class MemoryCompressionChange : IChange
    {
        readonly ICommandRunner _runner;

        public MemoryCompressionChange(ICommandRunner runner) { _runner = runner; }

        public string Key { get { return "MMAgent|MemoryCompression"; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return "False"; } }
        public string DefaultValue { get { return "True"; } }
        public bool TargetExists() { return ReadCurrent() != null; }

        // null when MMAgent cannot be read.
        public string ReadCurrent()
        {
            var r = PowerShellCache.Run(_runner, "(Get-MMAgent).MemoryCompression");
            var o = (r.Output ?? "").Trim();
            return r.ExitCode == 0 && (o == "True" || o == "False") ? o : null;
        }

        public void Write(string value)
        {
            string verb;
            if (value == "True") verb = "Enable";
            else if (value == "False") verb = "Disable";
            else throw new ArgumentException("Unknown memory compression value: " + value);
            var r = PowerShellCache.Run(_runner, verb + "-MMAgent -MemoryCompression");
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
