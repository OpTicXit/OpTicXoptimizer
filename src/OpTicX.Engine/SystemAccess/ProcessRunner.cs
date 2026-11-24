using System.Diagnostics;

namespace OpTicX.Engine.SystemAccess
{
    public class ProcessRunner : ICommandRunner
    {
        public CommandResult Run(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = new Process { StartInfo = psi })
            {
                var sb = new System.Text.StringBuilder();
                var gate = new object();
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (gate) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (gate) sb.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine(); p.BeginErrorReadLine();
                p.WaitForExit();
                lock (gate) return new CommandResult { ExitCode = p.ExitCode, Output = sb.ToString().TrimEnd() };
            }
        }
    }
}
