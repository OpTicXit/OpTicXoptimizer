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
        Dictionary<string, Lazy<CommandResult>> _answers; // null = no batch
        int _open; // batches at the same time (the first reading and a profile) share the answers; the last one to end forgets them
        TimeoutException _dismBusy; // DISM waits for Windows Update's own work: one timeout is enough, the next question would wait as long

        public BatchRunner(ICommandRunner inner) { _inner = inner; }

        /// <summary>Readings that need no program may ask Windows directly. Only the real app and CLI set it: with a made-up runner every answer comes from it.</summary>
        public bool Direct { get; set; }

        public IDisposable Batch()
        {
            lock (_gate)
            {
                _open++;
                // A new batch starts with fresh answers; whoever is waiting for an old one still gets it.
                _answers = new Dictionary<string, Lazy<CommandResult>>(StringComparer.OrdinalIgnoreCase); _dismBusy = null;
            }
            return new End(this);
        }

        class End : IDisposable
        {
            BatchRunner _r;
            public End(BatchRunner r) { _r = r; }
            public void Dispose()
            {
                var r = System.Threading.Interlocked.Exchange(ref _r, null);
                if (r != null) lock (r._gate) if (--r._open == 0) { r._answers = null; r._dismBusy = null; }
            }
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
            Lazy<CommandResult> answer = null;
            lock (_gate)
                if (_answers != null && reads)
                {
                    if (!_answers.TryGetValue(key, out answer))
                    {
                        if (_dismBusy != null && exe == "dism.exe") throw new TimeoutException(_dismBusy.Message);
                        // Asked by two threads at once, Windows answers once and both get it.
                        _answers[key] = answer = new Lazy<CommandResult>(() => _inner.Run(exe, args));
                    }
                }
            if (answer == null)
            {
                try { return _inner.Run(exe, args); }
                // Also after a failure: it may have changed something before failing.
                finally { if (!reads) Forget(exe); }
            }
            try { return answer.Value; }
            catch (Exception e)
            {
                lock (_gate)
                {
                    if (_answers != null && _answers.TryGetValue(key, out var a) && a == answer) _answers.Remove(key); // a failure is not an answer: the next one asks again
                    if (e is TimeoutException t && exe == "dism.exe" && _open > 0) _dismBusy = t;
                }
                throw;
            }
        }

        void Forget(string exe)
        {
            lock (_gate) if (_answers != null) foreach (var k in new List<string>(_answers.Keys)) if (k.StartsWith(exe + " ", StringComparison.OrdinalIgnoreCase)) _answers.Remove(k);
        }
    }
}
