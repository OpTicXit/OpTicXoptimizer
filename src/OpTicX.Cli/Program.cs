using System;
using System.IO;
using OpTicX.Engine.Engine;

namespace OpTicX.Cli
{
    static class Program
    {
        static int Main(string[] args)
        {
            var i = Array.IndexOf(args, "--catalog");
            var catalogDir = i >= 0 && i + 1 < args.Length
                ? args[i + 1]
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog");
            return OpTicX.Engine.Engine.Cli.Run(args, CliContext.CreateDefault(catalogDir), Console.Out);
        }
    }
}
