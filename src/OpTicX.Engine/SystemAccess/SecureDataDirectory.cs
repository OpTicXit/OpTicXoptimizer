using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace OpTicX.Engine.SystemAccess
{
    // %ProgramData%\OpTicXoptimizer holds backups an admin process restores from: non-admins must not write there.
    public static class SecureDataDirectory
    {
        static readonly SecurityIdentifier SystemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        static readonly SecurityIdentifier AdminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        static readonly SecurityIdentifier UsersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);

        const FileSystemRights WriteRights = FileSystemRights.WriteData | FileSystemRights.AppendData
            | FileSystemRights.WriteExtendedAttributes | FileSystemRights.WriteAttributes | FileSystemRights.Delete
            | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership
            | (FileSystemRights)0x40000000 /* GENERIC_WRITE */ | (FileSystemRights)0x10000000 /* GENERIC_ALL */;

        // Owner Administrators; SYSTEM + Administrators full control, Users read; inheritance from ProgramData cut.
        public static DirectorySecurity BuildSecurity()
        {
            var s = new DirectorySecurity();
            s.SetOwner(AdminsSid);
            s.SetAccessRuleProtection(true, false);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            s.AddAccessRule(new FileSystemAccessRule(SystemSid, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(AdminsSid, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(UsersSid, FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
            return s;
        }

        // Trusted = owned by SYSTEM/Administrators and no allow rule gives anyone else a write right.
        public static bool IsTrusted(FileSystemSecurity s)
        {
            var owner = s.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (owner == null || !(owner.Equals(SystemSid) || owner.Equals(AdminsSid))) return false;
            foreach (FileSystemAccessRule r in s.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            {
                if (r.AccessControlType != AccessControlType.Allow || (r.FileSystemRights & WriteRights) == 0) continue;
                var sid = r.IdentityReference as SecurityIdentifier;
                if (sid == null || !(sid.Equals(SystemSid) || sid.Equals(AdminsSid))) return false;
            }
            return true;
        }

        public static bool IsElevated()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return id.IsSystem || new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static void Ensure(string path) => Ensure(path, IsElevated());

        // Creates the folder with BuildSecurity(), or checks an existing one; resets an untrusted one when elevated.
        static void EnsureFolder(string path, bool elevated)
        {
            if (!Directory.Exists(path))
            {
                if (!elevated) throw new UnauthorizedAccessException("Cannot create " + path + " with safe permissions: run as administrator.");
                Directory.CreateDirectory(path, BuildSecurity());
            }
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException(path + " is a link or junction; refusing to use it. Delete it and run again as administrator.");
            if (IsTrusted(Directory.GetAccessControl(path))) return;
            if (!elevated)
                throw new UnauthorizedAccessException(path + " has an unsafe owner or lets non-administrators write to it; run as administrator to reset its permissions.");
            try { Directory.SetAccessControl(path, BuildSecurity()); }
            catch (Exception e) when (e is UnauthorizedAccessException || e is InvalidOperationException || e is PrivilegeNotHeldException)
            {
                throw new UnauthorizedAccessException("Could not reset the owner and permissions of " + path + ": " + e.Message, e);
            }
            if (!IsTrusted(Directory.GetAccessControl(path)))
                throw new UnauthorizedAccessException(path + " still has unsafe permissions after reset.");
        }

        public static void Ensure(string path, bool elevated)
        {
            EnsureFolder(path, elevated);
            QuarantineUntrusted(path, elevated, IsTrustedEntry);
        }

        static bool IsTrustedEntry(string entry) =>
            IsTrusted(Directory.Exists(entry) ? (FileSystemSecurity)Directory.GetAccessControl(entry) : File.GetAccessControl(entry));

        // Entries planted before the folder was secured keep their own owner/ACL (File.Replace even preserves it),
        // so a non-admin could keep editing a backup the elevated process restores from. Links are never followed.
        public static void QuarantineUntrusted(string dir, bool elevated, Func<string, bool> isTrusted)
        {
            string quarantine = null;
            foreach (var entry in Directory.GetFileSystemEntries(dir))
            {
                if (Path.GetFileName(entry).StartsWith(QuarantinePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                var isLink = (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0;
                if (!isLink && isTrusted(entry)) continue;
                if (!elevated)
                    throw new UnauthorizedAccessException(entry + " was not created by OpTicXoptimizer as administrator; run as administrator to move it aside.");
                if (quarantine == null)
                {
                    quarantine = Path.Combine(dir, QuarantinePrefix + DateTime.Now.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture));
                    Directory.CreateDirectory(quarantine);
                }
                var dest = Path.Combine(quarantine, Path.GetFileName(entry));
                if (Directory.Exists(entry)) Directory.Move(entry, dest); else File.Move(entry, dest);
            }
        }

        const string QuarantinePrefix = "untrusted-";
    }
}
