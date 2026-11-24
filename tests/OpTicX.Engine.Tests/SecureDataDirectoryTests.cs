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
    }
}
