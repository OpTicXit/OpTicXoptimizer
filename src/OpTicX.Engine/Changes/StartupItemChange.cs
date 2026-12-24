using System;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Tools;

namespace OpTicX.Engine.Changes
{
    /// Turns a program that starts with Windows off or on with the same flag Task Manager writes; the program
    /// and its Run entry stay, so turning it back on restores it exactly. Absent from the startup list = already off.
    public class StartupItemChange : IChange, IRemoval
    {
        readonly StartupItemSpec _spec;
        readonly IStartupItems _items;

        public StartupItemChange(StartupItemSpec spec, IStartupItems items) { _spec = spec; _items = items; }

        public string Key => "startup-item:" + _spec.Name;
        public Scope Scope => Scope.User;
        public string AppliedValue => _spec.Applied;
        // Without a list to look in, nothing is known.
        public bool DoneWhenMissing => _items != null && _spec.Applied == "off";
        public string DefaultValue => _spec.Default;

        StartupItem Find() => _items?.List().FirstOrDefault(i => string.Equals(i.Name, _spec.Name, StringComparison.OrdinalIgnoreCase));

        public bool TargetExists() => Find() != null;

        public string ReadCurrent()
        {
            var i = Find();
            if (i == null) throw new InvalidOperationException("startup item not found: " + _spec.Name);
            return !i.Enabled ? "off" : i.Flagged ? "on" : Unset;
        }

        // On with no flag at all: what is saved before the first change, so undoing leaves the registry exactly as it was.
        public const string Unset = "on-unset";

        public void Write(string value)
        {
            if (value != "on" && value != "off" && value != Unset) throw new ArgumentException("startup-item value must be on or off: " + value);
            var i = Find();
            if (i == null) throw new InvalidOperationException("startup item not found: " + _spec.Name);
            if (value == Unset) _items.ClearFlag(i);
            else _items.SetEnabled(i, value == "on");
        }
    }
}
