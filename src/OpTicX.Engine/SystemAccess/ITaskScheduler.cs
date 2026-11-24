namespace OpTicX.Engine.SystemAccess
{
    public interface ITaskScheduler
    {
        // null = the task (or its folder) does not exist.
        bool? IsEnabled(string path);
        void SetEnabled(string path, bool enabled);
    }
}
