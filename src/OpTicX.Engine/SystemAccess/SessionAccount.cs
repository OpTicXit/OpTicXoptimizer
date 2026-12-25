using System;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>
    /// Windows can ask for another account's password to open the app as administrator. The app then runs as that account,
    /// and everything personal (HKCU, the wallpaper, the start at sign-in) goes to it instead of to whoever is at the PC.
    /// </summary>
    public static class SessionAccount
    {
        const int UserName = 5, DomainName = 7; // WTS_INFO_CLASS

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int what, out IntPtr text, out int bytes);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr memory);

        static string Ask(int what)
        {
            if (!WTSQuerySessionInformationW(IntPtr.Zero, -1 /* this session */, what, out var p, out _)) return null;
            try { return Marshal.PtrToStringUni(p); } finally { WTSFreeMemory(p); }
        }

        /// <summary>Who signed in to this session; null when Windows does not say.</summary>
        static SecurityIdentifier SignedIn()
        {
            var user = Ask(UserName);
            return string.IsNullOrEmpty(user) ? null : (SecurityIdentifier)new NTAccount(Ask(DomainName) ?? "", user).Translate(typeof(SecurityIdentifier));
        }

        /// <summary>The account the app runs as when it is not the one signed in; null when it is the same or cannot be told.</summary>
        public static string Other()
        {
            try { using (var me = WindowsIdentity.GetCurrent()) return Other(SignedIn(), me.User, me.Name); }
            catch (Exception) { return null; } // no network for a work account, an old name: no notice rather than a wrong one
        }

        public static string Other(SecurityIdentifier signedIn, SecurityIdentifier runsAs, string runsAsName) =>
            signedIn == null || runsAs == null || signedIn.Equals(runsAs) ? null : runsAsName.Substring(runsAsName.LastIndexOf('\\') + 1);
    }
}
