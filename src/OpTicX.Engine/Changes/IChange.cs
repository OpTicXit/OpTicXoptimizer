namespace OpTicX.Engine.Changes
{
    public enum Scope { Machine, User }

    public static class Values { public const string Absent = "<absent>"; }

    /// <summary>A change that takes something away or turns it off: when that is not on the PC, there is nothing left to do.</summary>
    public interface IRemoval { bool DoneWhenMissing { get; } }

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
