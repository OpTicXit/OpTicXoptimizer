namespace OpTicX.Engine.Changes
{
    public enum Scope { Machine, User }

    public static class Values { public const string Absent = "<absent>"; }

    public interface IChange
    {
        string Key { get; }
        Scope Scope { get; }
        string AppliedValue { get; }
        string DefaultValue { get; }
        bool TargetExists();
        string ReadCurrent();
        // Values.Absent deletes / clears the value.
        void Write(string value);
    }
}
