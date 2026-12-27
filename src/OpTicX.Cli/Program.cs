using System;
using System.IO;
using OpTicX.Engine.Engine;

namespace OpTicX.Cli
{
    static class Program
    {
        static int Main(string[] args)
        {
            if (!OpTicX.Engine.Engine.Cli.ValidateArgs(args))
                return OpTicX.Engine.Engine.Cli.Run(args, null, Console.Out); // prints usage, returns 2
            if (OpTicX.Engine.Engine.Cli.IsMacmProbe(args))
                return OpTicX.Engine.Engine.Cli.Run(args, null, Console.Out); // no catalog needed
            try
            {
                if (args[0] == "--self-update" || args[0] == "--fan-guard" || args[0] == "--auto-update")
                    return OpTicX.Engine.Engine.Cli.Run(args, null, Console.Out); // no catalog next to the temp copy, or none needed
                if (args.Length == 1 && args[0] == "--boot-guard")
                    return OpTicX.Engine.Engine.Cli.Run(args, CliContext.ForBootGuard(), Console.Out); // no catalog needed
                // Skipped groups exit before the catalog load and WMI (playbook runs every group of every profile).
                if (OpTicX.Engine.Engine.Cli.SkipsUnprepared(args, CliContext.DefaultSessionFile, Console.Out,
                        new FileLog(CliContext.DefaultLogFile, OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure).Write))
                    return 0;
                var i = Array.IndexOf(args, "--catalog");
                var catalogDir = i >= 0 && i + 1 < args.Length
                    ? args[i + 1]
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog");
                return OpTicX.Engine.Engine.Cli.Run(args, CliContext.CreateDefault(catalogDir), Console.Out);
            }
            catch (Exception e)
            {
                Console.Out.WriteLine("ERROR: " + e.Message);
                try
                {
                    new FileLog(CliContext.DefaultLogFile, OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure)
                        .Write("error | " + e.Message);
                }
                catch { }
                return 3;
            }
        }
    }
}
