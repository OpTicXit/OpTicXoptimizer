namespace OpTicX.Engine.SystemAccess
{
    public class CommandResult { public int ExitCode { get; set; } public string Output { get; set; } }

    public interface ICommandRunner { CommandResult Run(string exe, string args); }
}
