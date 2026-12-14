using System;
using System.Runtime.InteropServices;

namespace OpTicX.App.Infrastructure
{
    /// <summary>WPF's drawing thread died (UCEERR_RENDERTHREADFAILURE): the graphics driver restarted or ran out of memory, usually with a game open.</summary>
    public static class DrawingLoss
    {
        public const string SoftwareArg = "--software"; // this run draws with the processor; the user's own setting stays as it was

        public static bool Is(Exception e)
        {
            for (; e != null; e = e.InnerException) if (e is COMException && e.HResult == unchecked((int)0x88980406)) return true;
            return false;
        }
    }
}
