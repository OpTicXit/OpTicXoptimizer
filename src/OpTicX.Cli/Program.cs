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
            try
            {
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
                    new FileLog(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "log.txt"), OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure)
                        .Write("error | " + e.Message);
                }
                catch { }
                return 3;
            }
        }
    }
}
