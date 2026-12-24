using System;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class TaskChange : IChange, IRemoval
    {
        readonly TaskSpec _spec;
        readonly ITaskScheduler _sched;

        public TaskChange(TaskSpec spec, ITaskScheduler scheduler) { _spec = spec; _sched = scheduler; }

        public string Key { get { return "task:" + _spec.Path; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public bool DoneWhenMissing => _spec.Applied == "disabled";
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return _sched.IsEnabled(_spec.Path) != null; }

        public string ReadCurrent()
        {
            var e = _sched.IsEnabled(_spec.Path);
            if (e == null) throw new InvalidOperationException("Task not found: " + _spec.Path);
            return e.Value ? "enabled" : "disabled";
        }

        public void Write(string value)
        {
            if (value != "enabled" && value != "disabled") throw new ArgumentException("Unknown task state: " + value);
            _sched.SetEnabled(_spec.Path, value == "enabled");
        }
    }
}
