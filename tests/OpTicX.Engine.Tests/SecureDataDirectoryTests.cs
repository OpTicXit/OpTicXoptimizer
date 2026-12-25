using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // Never touches %ProgramData%: only in-memory ACLs and folders under %TEMP%.
    public class SessionAccountTests
    {
        static readonly SecurityIdentifier A = new SecurityIdentifier("S-1-5-21-1-2-3-1001"), B = new SecurityIdentifier("S-1-5-21-1-2-3-1002");
        [Fact] public void Tells_only_when_it_is_surely_another_account()
        {
            Assert.Equal("Admin", SessionAccount.Other(A, B, @"PC\Admin"));
            Assert.Null(SessionAccount.Other(A, A, @"PC\Admin"));
            Assert.Null(SessionAccount.Other(null, B, @"PC\Admin"));
        }
    }

    public class SecureDataDirectoryTests : IDisposable
    {
        static readonly SecurityIdentifier Sys = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        static readonly SecurityIdentifier Admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        static readonly SecurityIdentifier Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        static readonly SecurityIdentifier Everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
        static readonly SecurityIdentifier AuthUsers = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);

        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-sec-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static DirectorySecurity With(SecurityIdentifier sid, FileSystemRights rights, AccessControlType type = AccessControlType.Allow)
        {
            var s = SecureDataDirectory.BuildSecurity();
            s.AddAccessRule(new FileSystemAccessRule(sid, rights, type));
            return s;
        }

        // Only an elevated token can make Administrators its default owner; a normal one is refused without throwing.
        [Fact] public void DefaultOwner_OnlyWhenElevated() =>
            Assert.Equal(SecureDataDirectory.IsElevated(), SecureDataDirectory.UseAdministratorsAsDefaultOwner());

        [Fact] public void BuildSecurity_IsTrusted() => Assert.True(SecureDataDirectory.IsTrusted(SecureDataDirectory.BuildSecurity()));

        [Fact] public void BuildSecurity_ProtectedOwnerAdminsThreeRules()
        {
            var s = SecureDataDirectory.BuildSecurity();
            Assert.True(s.AreAccessRulesProtected);
            Assert.Equal(Admins, s.GetOwner(typeof(SecurityIdentifier)));
            var rules = s.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
            Assert.Equal(3, rules.Count);
            Assert.Contains(rules, r => r.IdentityReference.Equals(Sys) && r.FileSystemRights == FileSystemRights.FullControl);
            Assert.Contains(rules, r => r.IdentityReference.Equals(Admins) && r.FileSystemRights == FileSystemRights.FullControl);
            Assert.Contains(rules, r => r.IdentityReference.Equals(Users) && (r.FileSystemRights & ~FileSystemRights.Synchronize) == FileSystemRights.ReadAndExecute);
            Assert.All(rules, r => Assert.Equal(InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, r.InheritanceFlags));
        }

        [Fact] public void OwnerSystem_Trusted()
        {
            var s = SecureDataDirectory.BuildSecurity(); s.SetOwner(Sys);
            Assert.True(SecureDataDirectory.IsTrusted(s));
        }

        [Fact] public void OwnerUsers_Untrusted()
        {
            var s = SecureDataDirectory.BuildSecurity(); s.SetOwner(Users);
            Assert.False(SecureDataDirectory.IsTrusted(s));
        }

        [Fact] public void OwnerCurrentUser_Untrusted()
        {
            var s = SecureDataDirectory.BuildSecurity();
            using (var id = WindowsIdentity.GetCurrent()) s.SetOwner(id.User);
            Assert.False(SecureDataDirectory.IsTrusted(s));
        }

        [Fact] public void NoOwner_Untrusted() => Assert.False(SecureDataDirectory.IsTrusted(new DirectorySecurity()));

        [Theory]
        [InlineData(FileSystemRights.Write)]
        [InlineData(FileSystemRights.CreateFiles)]
        [InlineData(FileSystemRights.AppendData)]
        [InlineData(FileSystemRights.Modify)]
        [InlineData(FileSystemRights.ChangePermissions)]
        [InlineData(FileSystemRights.Delete)]
        public void UsersWrite_Untrusted(FileSystemRights rights) => Assert.False(SecureDataDirectory.IsTrusted(With(Users, rights)));

        [Fact] public void EveryoneModify_Untrusted() => Assert.False(SecureDataDirectory.IsTrusted(With(Everyone, FileSystemRights.Modify)));
        [Fact] public void AuthenticatedUsersRead_Trusted() => Assert.True(SecureDataDirectory.IsTrusted(With(AuthUsers, FileSystemRights.ReadAndExecute)));
        [Fact] public void UsersWriteDenied_Trusted() => Assert.True(SecureDataDirectory.IsTrusted(With(Users, FileSystemRights.Write, AccessControlType.Deny)));

        [Fact] public void Ensure_Missing_NotElevated_ThrowsAndCreatesNothing()
        {
            var ex = Assert.Throws<UnauthorizedAccessException>(() => SecureDataDirectory.Ensure(_dir, elevated: false));
            Assert.Contains("administrator", ex.Message);
            Assert.False(Directory.Exists(_dir));
        }

        [Fact] public void Ensure_ExistingUserOwned_NotElevated_Throws()
        {
            Directory.CreateDirectory(_dir); // owned by the (non-SYSTEM) test user
            var ex = Assert.Throws<UnauthorizedAccessException>(() => SecureDataDirectory.Ensure(_dir, elevated: false));
            Assert.Contains(_dir, ex.Message);
            Assert.Contains("administrator", ex.Message);
        }

        // Real elevation check: succeeds when the test host is elevated, otherwise reports clearly.
        [Fact] public void Ensure_TempDir_SucceedsOrReportsNotElevated()
        {
            try
            {
                SecureDataDirectory.Ensure(_dir);
                Assert.True(SecureDataDirectory.IsElevated());
                Assert.True(SecureDataDirectory.IsTrusted(Directory.GetAccessControl(_dir)));
            }
            catch (UnauthorizedAccessException e)
            {
                Assert.False(SecureDataDirectory.IsElevated());
                Assert.Contains("administrator", e.Message);
            }
        }

        // Files planted before the folder was secured keep their attacker owner: they must never be read.
        string Planted(string name, string text = "{}")
        {
            Directory.CreateDirectory(_dir);
            var p = Path.Combine(_dir, name);
            File.WriteAllText(p, text);
            return p;
        }

        [Fact] public void Quarantine_UntrustedFile_Elevated_MovesItAside()
        {
            var p = Planted("backup-machine.json", "{\"evil\":1}");
            SecureDataDirectory.QuarantineUntrusted(_dir, elevated: true, isTrusted: _ => false);
            Assert.False(File.Exists(p));
            var moved = Directory.GetFiles(_dir, "backup-machine.json", SearchOption.AllDirectories).Single();
            Assert.StartsWith("untrusted-", Path.GetFileName(Path.GetDirectoryName(moved)));
            Assert.Equal("{\"evil\":1}", File.ReadAllText(moved));
        }

        [Fact] public void Quarantine_UntrustedFile_NotElevated_ThrowsAndLeavesIt()
        {
            var p = Planted("log.txt");
            var ex = Assert.Throws<UnauthorizedAccessException>(() => SecureDataDirectory.QuarantineUntrusted(_dir, elevated: false, isTrusted: _ => false));
            Assert.Contains("log.txt", ex.Message);
            Assert.True(File.Exists(p));
        }

        [Fact] public void Quarantine_TrustedFile_StaysInPlace()
        {
            var p = Planted("backup-machine.json");
            SecureDataDirectory.QuarantineUntrusted(_dir, elevated: true, isTrusted: _ => true);
            Assert.True(File.Exists(p));
            Assert.Empty(Directory.GetDirectories(_dir));
        }

        [Fact] public void Quarantine_SkipsEarlierQuarantineFolders()
        {
            Directory.CreateDirectory(Path.Combine(_dir, "untrusted-20260101000000"));
            SecureDataDirectory.QuarantineUntrusted(_dir, elevated: true, isTrusted: _ => false);
            Assert.Equal(new[] { "untrusted-20260101000000" }, Directory.GetDirectories(_dir).Select(Path.GetFileName));
        }

        // Another part of the app was saving: its temporary file goes while the folder is looked at.
        [Fact] public void Quarantine_FileGoneMeanwhile_IsNotAnError()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "gpu.txt.new"), "x");
            SecureDataDirectory.QuarantineUntrusted(_dir, elevated: true, isTrusted: f => { File.Delete(f); File.GetAccessControl(f); return true; });
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
        }

        [Fact] public void Quarantine_Junction_IsUntrustedEvenIfAclLooksFine()
        {
            var target = Path.Combine(Path.GetTempPath(), "opticx-target-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "keep.txt"), "x");
            try
            {
                Directory.CreateDirectory(_dir);
                var link = Path.Combine(_dir, "backup-machine.json.tmp");
                var r = new ProcessRunner().Run("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"");
                Assert.Equal(0, r.ExitCode);

                SecureDataDirectory.QuarantineUntrusted(_dir, elevated: true, isTrusted: _ => true);

                Assert.False(Directory.Exists(link));
                Assert.True(File.Exists(Path.Combine(target, "keep.txt"))); // the link moved, the target was not touched
            }
            finally
            {
                // A junction must be removed on its own (non-recursive) before the folder can be deleted.
                foreach (var q in Directory.Exists(_dir) ? Directory.GetDirectories(_dir) : new string[0])
                    foreach (var sub in Directory.GetDirectories(q))
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) Directory.Delete(sub);
                Directory.Delete(target, true);
            }
        }
    }
}
