namespace OpTicX.Engine.SystemAccess
{
    public interface ITaskScheduler
    {
        // null = the task (or its folder) does not exist.
        bool? IsEnabled(string path);
        void SetEnabled(string path, bool enabled);
    }

    /// <summary>For tasks with a random end in their name.</summary>
    public interface ITaskNames { System.Collections.Generic.IReadOnlyList<string> StartingWith(string path); }
}
