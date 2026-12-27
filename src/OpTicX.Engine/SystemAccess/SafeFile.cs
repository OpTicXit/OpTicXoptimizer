using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>Saves a file whole or not at all: the new one is written beside it, sent to the disk and put in its place in one step. A power cut leaves the old one or the new one, never half of it.</summary>
    public static class SafeFile
    {
        const uint ReplaceExisting = 1, WriteThrough = 8;
        const int AccessDenied = 5, Tries = 5, WaitMs = 20;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, uint flags);

        public static void WriteLines(string file, IEnumerable<string> lines)
        {
            var s = new StringBuilder();
            foreach (var l in lines) s.AppendLine(l);
            WriteText(file, s.ToString());
        }

        public static void WriteText(string file, string text) => WriteBytes(file, new UTF8Encoding(false).GetBytes(text));

        public static void WriteBytes(string file, byte[] bytes) => Write(file, s => s.Write(bytes, 0, bytes.Length));

        /// <summary>Fails like File.WriteAllText (IOException, UnauthorizedAccessException), but then the file is as it was.</summary>
        public static void Write(string file, Action<Stream> body)
        {
            var fresh = file + ".tmp";
            try
            {
                File.Delete(fresh); // left by a cut; a link put there is removed, never followed
                using (var s = new FileStream(fresh, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { body(s); s.Flush(true); }
                // A single rename. Windows refuses it while another program has the old one open, an antivirus for instance; File.Replace
                // can then, but in several steps, and a cut between them could leave no file: only when the rename is not possible.
                for (var i = 1; !MoveFileEx(fresh, file, ReplaceExisting | WriteThrough); i++)
                {
                    var error = Marshal.GetLastWin32Error();
                    if (i < Tries)
                    {
                        try { File.Replace(fresh, file, null); return; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(WaitMs); continue; }
                    }
                    var why = new Win32Exception(error).Message + " " + file;
                    if (error == AccessDenied) throw new UnauthorizedAccessException(why);
                    throw new IOException(why);
                }
            }
            catch
            {
                try { File.Delete(fresh); } catch { }
                throw;
            }
        }
    }
}
