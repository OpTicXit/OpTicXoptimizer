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

        public static void Ensure(string path)
        {
            var elevated = IsElevated();
            if (elevated) UseAdministratorsAsDefaultOwner();
            Ensure(path, elevated);
        }

        // An elevated token may make the user the owner of new files (AME Wizard's currentUserElevated does), and a
        // user-owned file fails IsTrusted, so the next run moved it aside (session, profile and backups were lost).
        // Making Administrators the default owner, as the "Default owner" UAC policy does, keeps our own files trusted.
        public static bool UseAdministratorsAsDefaultOwner()
        {
            if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustDefault | TokenQuery, out var token)) return false;
            var sid = new byte[AdminsSid.BinaryLength];
            AdminsSid.GetBinaryForm(sid, 0);
            var pSid = System.Runtime.InteropServices.Marshal.AllocHGlobal(sid.Length);
            var pOwner = System.Runtime.InteropServices.Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                System.Runtime.InteropServices.Marshal.Copy(sid, 0, pSid, sid.Length);
                System.Runtime.InteropServices.Marshal.WriteIntPtr(pOwner, pSid);
                return SetTokenInformation(token, TokenOwnerClass, pOwner, IntPtr.Size);
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FreeHGlobal(pOwner);
                System.Runtime.InteropServices.Marshal.FreeHGlobal(pSid);
                CloseHandle(token);
            }
        }

        const uint TokenAdjustDefault = 0x0080, TokenQuery = 0x0008;
        const int TokenOwnerClass = 4;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr token, int infoClass, IntPtr info, int length);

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
                // Another part of the app may be saving: its temporary file can go between the listing and here.
                try
                {
                    var isLink = (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0;
                    if (!isLink && isTrusted(entry)) continue;
                }
                catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { continue; }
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
