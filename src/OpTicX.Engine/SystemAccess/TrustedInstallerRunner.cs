using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    // Runs a command under the TrustedInstaller service's token — the only principal Windows lets
    // reconfigure its protected services (WinDefend, WdFilter, WdBoot, ...). Same mechanism
    // AtlasOS/AME use for the same protected-service class; only the technical steps are reused here.
    //
    // FAIL-CLOSED: every step below either succeeds or this throws InvalidOperationException.
    // There is no path that returns a fabricated "success" CommandResult: a caller (ServiceChange)
    // that gets a result back from Run() can trust the child process actually ran as TrustedInstaller.
    // Needs real elevation, so it is not unit-tested; the hardware smoke test (Task 8) covers it.
    public class TrustedInstallerRunner : ICommandRunner
    {
        const string ServiceName = "TrustedInstaller";

        // --- Service Control Manager: start TrustedInstaller and learn its PID ---
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenSCManagerW(string machineName, string databaseName, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenServiceW(IntPtr scm, string serviceName, uint access);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool StartServiceW(IntPtr service, uint argc, string[] argv);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool QueryServiceStatusEx(IntPtr service, int infoLevel, byte[] buffer, uint bufSize, out uint bytesNeeded);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool CloseServiceHandle(IntPtr handle);

        const uint SC_MANAGER_CONNECT = 0x0001;
        const uint SERVICE_START = 0x0010;
        const uint SERVICE_QUERY_STATUS = 0x0004;
        const int SC_STATUS_PROCESS_INFO = 0;
        const int SERVICE_RUNNING = 4;
        const int SERVICE_START_PENDING = 2;
        const int ERROR_SERVICE_ALREADY_RUNNING = 1056;

        // --- open the TrustedInstaller process and duplicate its token ---
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool DuplicateTokenEx(IntPtr existingToken, uint desiredAccess, IntPtr tokenAttributes,
            int impersonationLevel, int tokenType, out IntPtr newToken);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);

        const uint PROCESS_QUERY_INFORMATION = 0x0400;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000; // granted more widely than full QUERY_INFORMATION; enough for OpenProcessToken
        const uint TOKEN_DUPLICATE = 0x0002;
        const uint TOKEN_QUERY = 0x0008;
        const uint TOKEN_ASSIGN_PRIMARY = 0x0001;
        const uint TOKEN_IMPERSONATE = 0x0004;
        const int SecurityImpersonation = 2; // SECURITY_IMPERSONATION_LEVEL
        const int TokenPrimaryType = 1; // TOKEN_TYPE: TokenPrimary — CreateProcessWithTokenW rejects impersonation tokens (error 1349)

        // --- run the child impersonating the duplicated token ---
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessWithTokenW(IntPtr token, uint logonFlags, string applicationName,
            StringBuilder commandLine, uint creationFlags, IntPtr environment, string currentDirectory,
            ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct StartupInfo
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessInformation { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [StructLayout(LayoutKind.Sequential)]
        struct SecurityAttributes { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CreatePipe(out IntPtr readHandle, out IntPtr writeHandle, ref SecurityAttributes pipeAttrs, uint size);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(IntPtr handle, byte[] buffer, uint toRead, out uint read, IntPtr overlapped);
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

        const uint CREATE_NO_WINDOW = 0x08000000;
        const uint LOGON_WITH_PROFILE = 0x00000001;
        const uint STARTF_USESTDHANDLES = 0x00000100;
        const uint HANDLE_FLAG_INHERIT = 0x00000001;
        const uint INFINITE = 0xFFFFFFFF;

        static void Throw(string what)
        {
            var err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException("TrustedInstallerRunner: " + what + " (Win32 error " + err + ")");
        }

        public CommandResult Run(string exe, string args)
        {
            IntPtr scm = IntPtr.Zero, svc = IntPtr.Zero, proc = IntPtr.Zero, procToken = IntPtr.Zero, dupToken = IntPtr.Zero;
            IntPtr outRead = IntPtr.Zero, outWrite = IntPtr.Zero, errRead = IntPtr.Zero, errWrite = IntPtr.Zero;
            IntPtr hProcess = IntPtr.Zero, hThread = IntPtr.Zero;
            try
            {
                // 1) Start TrustedInstaller if needed and get its PID.
                scm = OpenSCManagerW(null, null, SC_MANAGER_CONNECT);
                if (scm == IntPtr.Zero) Throw("cannot open the Service Control Manager (need admin)");
                svc = OpenServiceW(scm, ServiceName, SERVICE_START | SERVICE_QUERY_STATUS);
                if (svc == IntPtr.Zero) Throw("cannot open the TrustedInstaller service");
                int pid = EnsureRunningAndGetPid(svc);

                // 2) Duplicate TrustedInstaller's primary token into one we can use ourselves.
                //    CreateProcessWithTokenW (step 4) needs only SeImpersonatePrivilege, which an
                //    elevated admin token already holds — unlike CreateProcessAsUser, which would
                //    also need SeAssignPrimaryTokenPrivilege/SeIncreaseQuotaPrivilege.
                //
                //    TrustedInstaller runs as SYSTEM, and the DACL on its token does not grant the
                //    Administrators group access: OpenProcessToken fails with ERROR_ACCESS_DENIED (5)
                //    until SeDebugPrivilege is on, which lets an elevated admin open any process's token.
                try { Privilege.Enable("SeDebugPrivilege"); }
                catch (System.ComponentModel.Win32Exception ex)
                { throw new InvalidOperationException("TrustedInstallerRunner: cannot enable SeDebugPrivilege (need admin) — " + ex.Message, ex); }
                // Limited-information access is enough to open the token and is granted where full QUERY_INFORMATION is denied.
                proc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (proc == IntPtr.Zero) proc = OpenProcess(PROCESS_QUERY_INFORMATION, false, pid);
                if (proc == IntPtr.Zero) Throw("cannot open the TrustedInstaller process (pid " + pid + ")");
                if (!OpenProcessToken(proc, TOKEN_DUPLICATE | TOKEN_QUERY, out procToken))
                    Throw("cannot open the TrustedInstaller process token");
                if (!DuplicateTokenEx(procToken, TOKEN_QUERY | TOKEN_IMPERSONATE | TOKEN_DUPLICATE | TOKEN_ASSIGN_PRIMARY,
                        IntPtr.Zero, SecurityImpersonation, TokenPrimaryType, out dupToken))
                    Throw("cannot duplicate the TrustedInstaller token");

                // 3) Pipes for stdout/stderr, same shape as ProcessRunner's redirection.
                var pipeAttrs = new SecurityAttributes { nLength = Marshal.SizeOf(typeof(SecurityAttributes)), bInheritHandle = true };
                if (!CreatePipe(out outRead, out outWrite, ref pipeAttrs, 0)) Throw("cannot create stdout pipe");
                if (!SetHandleInformation(outRead, HANDLE_FLAG_INHERIT, 0)) Throw("cannot un-inherit stdout read handle");
                if (!CreatePipe(out errRead, out errWrite, ref pipeAttrs, 0)) Throw("cannot create stderr pipe");
                if (!SetHandleInformation(errRead, HANDLE_FLAG_INHERIT, 0)) Throw("cannot un-inherit stderr read handle");

                var si = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)) };
                si.dwFlags = (int)STARTF_USESTDHANDLES;
                si.hStdOutput = outWrite;
                si.hStdError = errWrite;

                var fullExe = ProcessRunner.ResolveExe(exe);
                var cmdLine = new StringBuilder("\"" + fullExe + "\" " + args);

                // 4) Launch the target as TrustedInstaller. The duplicated token's SID/privileges are
                //    what actually elevates the child beyond our own (admin) context.
                ProcessInformation pi;
                bool created = CreateProcessWithTokenW(dupToken, LOGON_WITH_PROFILE, null, cmdLine,
                    CREATE_NO_WINDOW, IntPtr.Zero, Environment.SystemDirectory, ref si, out pi);
                if (!created) Throw("CreateProcessWithTokenW failed for " + fullExe + " " + args);
                hProcess = pi.hProcess; hThread = pi.hThread;

                // We hold the only write handles; closing them lets ReadFile see EOF once the child exits.
                CloseHandle(outWrite); outWrite = IntPtr.Zero;
                CloseHandle(errWrite); errWrite = IntPtr.Zero;

                // shortcut: reads stdout fully before stderr, which could deadlock a chatty child whose
                // stderr pipe fills first. sc.exe's output is a couple of lines, so this is safe here;
                // upgrade to async reads before reusing this runner for a noisier command.
                var output = ReadAll(outRead) + ReadAll(errRead);
                WaitForSingleObject(hProcess, INFINITE);
                uint exitCode;
                if (!GetExitCodeProcess(hProcess, out exitCode)) Throw("cannot read the child's exit code");

                return new CommandResult { ExitCode = (int)exitCode, Output = output.TrimEnd() };
            }
            finally
            {
                foreach (var h in new[] { outRead, outWrite, errRead, errWrite, dupToken, procToken, proc, hProcess, hThread })
                    if (h != IntPtr.Zero) CloseHandle(h);
                if (svc != IntPtr.Zero) CloseServiceHandle(svc);
                if (scm != IntPtr.Zero) CloseServiceHandle(scm);
            }
        }

        int EnsureRunningAndGetPid(IntPtr svc)
        {
            for (int i = 0; i < 50; i++) // ~5s
            {
                var status = QueryStatus(svc);
                if (status.dwCurrentState == SERVICE_RUNNING)
                {
                    if (status.dwProcessId == 0) Throw("TrustedInstaller reports running but has no PID");
                    return (int)status.dwProcessId;
                }
                if (status.dwCurrentState != SERVICE_START_PENDING)
                {
                    if (!StartServiceW(svc, 0, null) && Marshal.GetLastWin32Error() != ERROR_SERVICE_ALREADY_RUNNING)
                        Throw("cannot start the TrustedInstaller service");
                }
                Thread.Sleep(100);
            }
            Throw("TrustedInstaller did not reach the running state in time");
            return 0; // unreachable: Throw always throws
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ServiceStatusProcess
        {
            public int dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode,
                dwCheckPoint, dwWaitHint;
            public uint dwProcessId, dwServiceFlags;
        }

        static ServiceStatusProcess QueryStatus(IntPtr svc)
        {
            var size = Marshal.SizeOf(typeof(ServiceStatusProcess));
            var buf = new byte[size];
            uint needed;
            if (!QueryServiceStatusEx(svc, SC_STATUS_PROCESS_INFO, buf, (uint)size, out needed))
                Throw("cannot query the TrustedInstaller service status");
            var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try { return (ServiceStatusProcess)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(ServiceStatusProcess)); }
            finally { handle.Free(); }
        }

        static string ReadAll(IntPtr pipeRead)
        {
            var sb = new StringBuilder();
            var buf = new byte[4096];
            uint read;
            while (ReadFile(pipeRead, buf, (uint)buf.Length, out read, IntPtr.Zero) && read > 0)
                sb.Append(ProcessRunner.OutputEncoding.GetString(buf, 0, (int)read));
            return sb.ToString();
        }
    }
}
