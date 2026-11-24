using System;
using System.Collections.Generic;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class TaskChangeTests
    {
        const string P = @"\OpTicX\Demo";

        class FakeScheduler : ITaskScheduler
        {
            public Dictionary<string, bool> Tasks = new Dictionary<string, bool>();
            public List<string> Calls = new List<string>();
            public bool? IsEnabled(string path) { bool v; return Tasks.TryGetValue(path, out v) ? (bool?)v : null; }
            public void SetEnabled(string path, bool enabled) { Calls.Add(path + "=" + enabled); Tasks[path] = enabled; }
        }

        readonly FakeScheduler _s = new FakeScheduler();
        TaskChange T() => new TaskChange(new TaskSpec { Path = P, Applied = "disabled", Default = "enabled" }, _s);

        [Fact] public void Key_And_Scope()
        { Assert.Equal("task:" + P, T().Key); Assert.Equal(Scope.Machine, T().Scope); Assert.Equal("disabled", T().AppliedValue); Assert.Equal("enabled", T().DefaultValue); }

        [Fact] public void TaskChange_ReadsDisabled()
        { _s.Tasks[P] = false; Assert.Equal("disabled", T().ReadCurrent()); _s.Tasks[P] = true; Assert.Equal("enabled", T().ReadCurrent()); }

        [Fact] public void TaskChange_WriteEnabled_CallsSetEnabledTrue()
        { T().Write("enabled"); T().Write("disabled"); Assert.Equal(new[] { P + "=True", P + "=False" }, _s.Calls); }

        [Fact] public void TaskChange_Missing_TargetExistsFalse()
        { Assert.False(T().TargetExists()); Assert.Throws<InvalidOperationException>(() => T().ReadCurrent()); _s.Tasks[P] = true; Assert.True(T().TargetExists()); }

        [Fact] public void Write_Unknown_Throws()
        { Assert.Throws<ArgumentException>(() => T().Write("bogus")); Assert.Throws<ArgumentException>(() => T().Write(Values.Absent)); }
    }
}
