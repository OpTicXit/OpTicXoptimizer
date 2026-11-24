using System.Collections.Generic;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeCommandRunner : ICommandRunner
    {
        public readonly List<KeyValuePair<string, string>> Calls = new List<KeyValuePair<string, string>>();
        // Per-args results ("exe args"); anything else gets Default.
        public readonly Dictionary<string, CommandResult> Results = new Dictionary<string, CommandResult>();
        public CommandResult Default = new CommandResult { ExitCode = 0, Output = "" };

        public CommandResult Run(string exe, string args)
        {
            Calls.Add(new KeyValuePair<string, string>(exe, args));
            CommandResult r;
            return Results.TryGetValue(exe + " " + args, out r) ? r : Default;
        }
    }
}
