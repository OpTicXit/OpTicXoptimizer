using System;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class BcdChange : IChange
    {
        const string Absent = "<absent>";
        readonly BcdSpec _spec;
        readonly ICommandRunner _runner;

        public BcdChange(BcdSpec spec, ICommandRunner runner) { _spec = spec; _runner = runner; }

        public string Key { get { return "bcd:" + _spec.Element; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var r = _runner.Run("bcdedit.exe", "/enum {current}");
            if (r.ExitCode != 0) throw new InvalidOperationException("bcdedit failed (" + r.ExitCode + "): " + r.Output);
            foreach (var raw in (r.Output ?? "").Split('\n'))
            {
                var line = raw.Trim();
                var i = line.IndexOfAny(new[] { ' ', '\t' });
                var token = i < 0 ? line : line.Substring(0, i);
                if (!string.Equals(token, _spec.Element, StringComparison.OrdinalIgnoreCase)) continue;
                var v = (i < 0 ? "" : line.Substring(i).Trim()).ToLowerInvariant();
                return v == "yes" || v == "sí" || v == "si" ? "yes" : v;
            }
            return Absent;
        }

        public void Write(string value)
        {
            var args = value == Absent
                ? "/deletevalue {current} " + _spec.Element
                : "/set {current} " + _spec.Element + " " + value;
            var r = _runner.Run("bcdedit.exe", args);
            if (r.ExitCode != 0) throw new InvalidOperationException("bcdedit failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
