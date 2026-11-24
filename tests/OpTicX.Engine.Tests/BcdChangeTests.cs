using System;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class BcdChangeTests
    {
        readonly FakeCommandRunner _run = new FakeCommandRunner();

        BcdChange Bcd(string element = "disabledynamictick") => new BcdChange(
            new BcdSpec { Element = element, Applied = "yes", Default = "<absent>" }, _run);

        static string Fixture(string name) =>
            File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fixtures", name), Encoding.UTF8);

        void Output(string text) { _run.Default = new CommandResult { ExitCode = 0, Output = text }; }

        [Fact] public void Key_And_Scope()
        { Assert.Equal("bcd:disabledynamictick", Bcd().Key); Assert.Equal(Scope.Machine, Bcd().Scope); Assert.True(Bcd().TargetExists()); }

        [Fact] public void Read_Spanish_Yes()
        {
            Output(Fixture("bcdedit-es.txt"));
            Assert.Equal("yes", Bcd().ReadCurrent());
            Assert.Equal("/enum {current}", _run.Calls[0].Value);
            Assert.Equal("bcdedit.exe", _run.Calls[0].Key);
        }
        [Fact] public void Read_Cp850Decoded_Spanish_Yes()
        {
            var enc = Encoding.GetEncoding(850);
            Output(enc.GetString(enc.GetBytes("disabledynamictick      S").Concat(new byte[] { 0xA1 }).ToArray()));
            Assert.Equal("yes", Bcd().ReadCurrent());
        }
        [Fact] public void Read_English_Yes() { Output(Fixture("bcdedit-en.txt")); Assert.Equal("yes", Bcd().ReadCurrent()); }
        [Fact] public void Read_Missing_Absent() { Output(Fixture("bcdedit-en.txt")); Assert.Equal("<absent>", Bcd("useplatformtick").ReadCurrent()); }
        [Fact] public void Read_Matches_FirstToken_Exactly()
        {
            Output(Fixture("bcdedit-en.txt"));
            Assert.Equal("<absent>", Bcd("n").ReadCurrent());
            Assert.Equal("optin", Bcd("nx").ReadCurrent());
        }
        [Fact] public void Read_Failure_Throws()
        {
            _run.Default = new CommandResult { ExitCode = 1, Output = "Access denied" };
            var ex = Assert.Throws<InvalidOperationException>(() => Bcd().ReadCurrent());
            Assert.Contains("Access denied", ex.Message);
        }

        [Fact] public void Write_Absent_Deletes()
        { Bcd().Write("<absent>"); Assert.Equal("/deletevalue {current} disabledynamictick", Assert.Single(_run.Calls).Value); }
        [Fact] public void Write_Value_Sets()
        { Bcd().Write("yes"); Assert.Equal("/set {current} disabledynamictick yes", Assert.Single(_run.Calls).Value); }
        [Fact] public void Write_Failure_Throws()
        {
            _run.Default = new CommandResult { ExitCode = 1, Output = "Access denied" };
            var ex = Assert.Throws<InvalidOperationException>(() => Bcd().Write("yes"));
            Assert.Contains("Access denied", ex.Message);
        }
    }
}
