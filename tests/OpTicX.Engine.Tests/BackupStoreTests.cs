using System;
using System.IO;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class BackupStoreTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-bk-" + Guid.NewGuid().ToString("N"));
        private string M => Path.Combine(_dir, "m", "backup-machine.json");
        private string U => Path.Combine(_dir, "u", "backup-user.json");
        private BackupStore New() => new BackupStore(M, U);

        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Fact]
        public void SaveIfAbsent_ThenTryGet_ReturnsValue()
        {
            var s = New();
            s.SaveIfAbsent(Scope.Machine, @"HKLM\k|v", "5");
            Assert.True(s.TryGet(Scope.Machine, @"HKLM\k|v", out var v));
            Assert.Equal("5", v);
            Assert.False(s.TryGet(Scope.Machine, "other", out _));
        }

        [Fact]
        public void SaveIfAbsent_DoesNotOverwrite()
        {
            var s = New();
            s.SaveIfAbsent(Scope.User, "k", "1");
            s.SaveIfAbsent(Scope.User, "k", "0");
            Assert.True(s.TryGet(Scope.User, "k", out var v));
            Assert.Equal("1", v);
        }

        [Fact]
        public void Scopes_AreSeparateFiles()
        {
            var s = New();
            s.SaveIfAbsent(Scope.User, "k", "1");
            Assert.False(s.TryGet(Scope.Machine, "k", out _));
            Assert.True(File.Exists(U));
            Assert.False(File.Exists(M));
        }

        [Fact]
        public void Persists_AcrossInstances()
        {
            New().SaveIfAbsent(Scope.Machine, "k", "<absent>");
            Assert.True(New().TryGet(Scope.Machine, "k", out var v));
            Assert.Equal("<absent>", v);
        }

        [Fact]
        public void File_HasFormatVersion1()
        {
            New().SaveIfAbsent(Scope.User, "k", "v");
            var text = File.ReadAllText(U);
            Assert.Contains("\"formatVersion\":1", text);
            Assert.Contains("\"entries\":{\"k\":\"v\"}", text);
        }

        [Fact]
        public void CorruptFile_ThrowsAndKeepsFile()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(U));
            File.WriteAllText(U, "{not json");
            var before = File.ReadAllBytes(U);
            var s = New();
            Assert.Throws<BackupCorruptException>(() => s.TryGet(Scope.User, "k", out _));
            Assert.Throws<BackupCorruptException>(() => s.SaveIfAbsent(Scope.User, "k", "1"));
            Assert.Throws<BackupCorruptException>(() => s.Remove(Scope.User, "k"));
            Assert.Equal(before, File.ReadAllBytes(U));
        }

        [Fact]
        public void UnsupportedFormatVersion_Throws()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(U));
            File.WriteAllText(U, "{\"formatVersion\":2,\"entries\":{}}");
            Assert.Throws<BackupCorruptException>(() => New().TryGet(Scope.User, "k", out _));
        }

        [Fact]
        public void Remove_DeletesEntry()
        {
            var s = New();
            s.SaveIfAbsent(Scope.User, "a", "1");
            s.SaveIfAbsent(Scope.User, "b", "2");
            s.Remove(Scope.User, "a");
            Assert.False(s.TryGet(Scope.User, "a", out _));
            Assert.True(s.TryGet(Scope.User, "b", out _));
            s.Remove(Scope.User, "missing");
        }

        [Fact]
        public void NoTempFilesLeftBehind()
        {
            var s = New();
            s.SaveIfAbsent(Scope.User, "a", "1");
            s.SaveIfAbsent(Scope.User, "b", "2");
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(U)));
        }

        [Fact]
        public void CreateDefault_UsesDocumentedPaths()
        {
            var s = BackupStore.CreateDefault();
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "backup-machine.json"), s.MachineFile);
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "backup-user.json"), s.UserFile);
        }
    }
}
