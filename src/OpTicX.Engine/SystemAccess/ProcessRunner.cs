using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    public class ProcessRunner : ICommandRunner
    {
        public const int DefaultTimeoutMs = 120000;
        const int FlushMs = 5000;
        readonly int _timeoutMs;

        public ProcessRunner(int timeoutMs = DefaultTimeoutMs) { _timeoutMs = timeoutMs; }

        [DllImport("kernel32.dll")] static extern uint GetOEMCP();

        // Console tools write OEM bytes to redirected pipes.
        public static Encoding OutputEncoding { get { return Encoding.GetEncoding((int)GetOEMCP()); } }

        // A bare name runs from System32, never from the working directory or PATH.
        // PowerShell is the exception: it lives in System32\WindowsPowerShell\v1.0, not in System32 itself.
        public static string ResolveExe(string exe) =>
            !string.IsNullOrEmpty(Path.GetDirectoryName(exe)) ? exe
            : string.Equals(exe, "powershell.exe", StringComparison.OrdinalIgnoreCase) ? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", exe)
            : Path.Combine(Environment.SystemDirectory, exe);

        public CommandResult Run(string exe, string args)
        {
            var psi = new ProcessStartInfo(ResolveExe(exe), args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = OutputEncoding, StandardErrorEncoding = OutputEncoding
            };
            using (var p = new Process { StartInfo = psi })
            {
                var sb = new StringBuilder();
                var gate = new object();
                // Own threads, not the pool's: on a busy PC a pool thread can come after the wait below has ended, and the output would be lost.
                Thread Read(StreamReader r)
                {
                    var t = new Thread(() => { try { string l; while ((l = r.ReadLine()) != null) lock (gate) sb.AppendLine(l); } catch (IOException) { } catch (ObjectDisposedException) { } }) { IsBackground = true };
                    t.Start(); return t;
                }
                p.Start();
                var output = Read(p.StandardOutput); var error = Read(p.StandardError);
                if (!p.WaitForExit(_timeoutMs))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                    throw new TimeoutException("Command timed out after " + _timeoutMs + " ms and was killed: " + exe + " " + args);
                }
                // The rest of the output. Bounded: a program it left running keeps the pipes open, and WaitForExit() would wait for that one forever.
                if (output.Join(FlushMs)) error.Join(FlushMs);
                lock (gate) return new CommandResult { ExitCode = p.ExitCode, Output = sb.ToString().TrimEnd() };
            }
        }
    }
}
