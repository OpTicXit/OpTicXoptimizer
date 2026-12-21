using System;
using System.Collections.Generic;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>
    /// During a batch (applying a profile) the same question to Windows is asked once: the whole catalog is read several times there,
    /// and on a slow PC each program start takes seconds. Any other command of the same program forgets its answers. Outside a batch nothing is kept.
    /// </summary>
    public class BatchRunner : ICommandRunner
    {
        readonly ICommandRunner _inner;
        readonly object _gate = new object();
        Dictionary<string, CommandResult> _answers; // null = no batch
        TimeoutException _dismBusy; // DISM waits for Windows Update's own work: one timeout is enough, the next question would wait as long

        public BatchRunner(ICommandRunner inner) { _inner = inner; }

        public IDisposable Batch()
        {
            lock (_gate) { _answers = new Dictionary<string, CommandResult>(StringComparer.OrdinalIgnoreCase); _dismBusy = null; }
            return new End(this);
        }

        class End : IDisposable
        {
            readonly BatchRunner _r;
            public End(BatchRunner r) { _r = r; }
            public void Dispose() { lock (_r._gate) { _r._answers = null; _r._dismBusy = null; } }
        }

        static bool OnlyReads(string exe, string args)
        {
            bool Starts(string s) => args.StartsWith(s, StringComparison.OrdinalIgnoreCase);
            switch (exe)
            {
                case "dism.exe": return args.IndexOf(" /Get-", StringComparison.OrdinalIgnoreCase) >= 0;
                case "powercfg.exe": return Starts("/query ") || Starts("/qh ") || args == "/list" || args == "/getactivescheme";
                case "bcdedit.exe": return Starts("/enum ");
                case "powershell.exe": return args.IndexOf("-Command \"(Get-MMAgent).", StringComparison.Ordinal) >= 0;
                default: return false;
            }
        }

        public CommandResult Run(string exe, string args)
        {
            var reads = OnlyReads(exe, args ?? "");
            var key = exe + " " + args;
            Dictionary<string, CommandResult> batch;
            lock (_gate)
            {
                batch = _answers;
                if (batch != null && reads)
                {
                    if (batch.TryGetValue(key, out var known)) return known;
                    if (_dismBusy != null && exe == "dism.exe") throw new TimeoutException(_dismBusy.Message);
                }
            }
            if (batch == null) return _inner.Run(exe, args);
            try
            {
                var r = _inner.Run(exe, args);
                if (reads) lock (_gate) batch[key] = r;
                return r;
            }
            catch (TimeoutException e) when (reads && exe == "dism.exe") { lock (_gate) _dismBusy = e; throw; }
            finally
            {
                // Also after a failure: it may have changed something before failing.
                if (!reads) lock (_gate) foreach (var k in new List<string>(batch.Keys)) if (k.StartsWith(exe + " ", StringComparison.OrdinalIgnoreCase)) batch.Remove(k);
            }
        }
    }
}
