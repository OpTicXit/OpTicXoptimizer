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
        public void EnsureMachineDir_CalledForMachineFileOnly()
        {
            var calls = new System.Collections.Generic.List<string>();
            var s = new BackupStore(M, U, calls.Add);
            s.SaveIfAbsent(Scope.User, "k", "1");
            s.TryGet(Scope.User, "k", out _);
            s.Remove(Scope.User, "k");
            Assert.Empty(calls);
            s.SaveIfAbsent(Scope.Machine, "k", "1");
            s.TryGet(Scope.Machine, "k", out _);
            s.Remove(Scope.Machine, "k");
            Assert.Equal(new[] { Path.GetDirectoryName(M), Path.GetDirectoryName(M) }, calls); // both writes; the look-up between them shares the first
        }

        // A run of look-ups shares one check of the folder; a write never trusts an earlier one.
        [Fact]
        public void EnsureMachineDir_SharedByLookUps_NeverByWrites()
        {
            var checks = 0; var bad = false;
            var s = new BackupStore(M, U, d => { checks++; if (bad) throw new UnauthorizedAccessException("unsafe"); Directory.CreateDirectory(d); });
            for (var i = 0; i < 50; i++) s.TryGet(Scope.Machine, "k" + i, out _);
            Assert.InRange(checks, 1, 5);
            bad = true;
            Assert.Throws<UnauthorizedAccessException>(() => s.SaveIfAbsent(Scope.Machine, "k", "1"));
            Assert.Throws<UnauthorizedAccessException>(() => s.TryGet(Scope.Machine, "k", out _)); // a failed check is not remembered as good
            Assert.False(File.Exists(M));
        }

        [Fact]
        public void EnsureMachineDir_Throws_NothingWritten()
        {
            var s = new BackupStore(M, U, d => throw new UnauthorizedAccessException("unsafe"));
            Assert.Throws<UnauthorizedAccessException>(() => s.SaveIfAbsent(Scope.Machine, "k", "1"));
            Assert.False(File.Exists(M));
        }

        [Theory]
        [InlineData(Scope.User, BackupStore.UserMutexName)]
        [InlineData(Scope.Machine, BackupStore.MachineMutexName)]
        public void LockHeldByOtherProcess_TimesOutClearly(Scope scope, string mutexName)
        {
            Assert.Equal(scope == Scope.User ? @"Local\OpTicXoptimizer-backup-user" : @"Global\OpTicXoptimizer-backup", mutexName);
            using (var acquired = new System.Threading.ManualResetEventSlim())
            using (var release = new System.Threading.ManualResetEventSlim())
            {
                var holder = new System.Threading.Thread(() =>
                {
                    using (var m = new System.Threading.Mutex(false, mutexName))
                    {
                        m.WaitOne();
                        acquired.Set();
                        release.Wait();
                        m.ReleaseMutex();
                    }
                });
                holder.Start();
                acquired.Wait();
                try
                {
                    var s = New(); s.LockTimeout = TimeSpan.FromMilliseconds(100);
                    var ex = Assert.Throws<TimeoutException>(() => s.SaveIfAbsent(scope, "k", "1"));
                    Assert.Contains(mutexName, ex.Message);
                    Assert.False(File.Exists(scope == Scope.User ? U : M));
                }
                finally { release.Set(); holder.Join(); }
                New().SaveIfAbsent(scope, "k", "1"); // works once released
                Assert.True(New().TryGet(scope, "k", out _));
            }
        }

        [Fact]
        public void CreateDefault_UsesDocumentedPaths()
        {
            var s = BackupStore.CreateDefault();
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "backup-machine.json"), s.MachineFile);
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "backup-user.json"), s.UserFile);
        }

        [Fact]
        public void Keys_FiltersByPrefix()
        {
            var s = New();
            s.SaveIfAbsent(Scope.Machine, "device:a", "1");
            s.SaveIfAbsent(Scope.Machine, "device:b", "1");
            s.SaveIfAbsent(Scope.Machine, "power-attr:x", "1");
            Assert.Equal(2, s.Keys(Scope.Machine, "device:").Count);
        }
    }
}
