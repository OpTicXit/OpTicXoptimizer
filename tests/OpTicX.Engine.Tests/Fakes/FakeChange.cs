using OpTicX.Engine.Changes;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeChange : IChange
    {
        public string Key { get; set; }
        public Scope Scope { get; set; } = Scope.Machine;
        public string AppliedValue { get; set; }
        public string DefaultValue { get; set; }
        public bool Exists = true;
        public string Value;
        public int Writes;

        public FakeChange(string key, string value, string applied, string def)
        { Key = key; Value = value; AppliedValue = applied; DefaultValue = def; }

        public bool TargetExists() => Exists;
        public string ReadCurrent() => Value;
        public virtual void Write(string value) { Value = value; Writes++; }
    }
}
