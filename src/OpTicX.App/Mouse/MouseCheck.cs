using System.Collections.Generic;
using System.Linq;

namespace OpTicX.App.Mouse
{
    // Maintenance check: which buttons and wheel directions work, and switch chatter (a worn switch sends a
    // second press a few ms after release, which games read as a double click).
    public class MouseCheck
    {
        public const long ChatterMs = 25; // real switch bounce is ~5-30 ms; fast human double clicks are slower
        public static readonly string[] All = { "Left", "Right", "Middle", "XButton1", "XButton2", "WheelUp", "WheelDown" };
        readonly HashSet<string> seen = new HashSet<string>();
        readonly Dictionary<string, long> lastUp = new Dictionary<string, long>();
        readonly Dictionary<string, int> chatter = new Dictionary<string, int>();
        readonly Dictionary<string, int> presses = new Dictionary<string, int>();

        public void Down(string button, long ms)
        {
            seen.Add(button);
            presses[button] = Presses(button) + 1;
            if (lastUp.TryGetValue(button, out var up) && ms - up >= 0 && ms - up < ChatterMs) chatter[button] = Chatter(button) + 1;
        }

        public void Up(string button, long ms) => lastUp[button] = ms;
        public void Wheel(int delta) => seen.Add(delta > 0 ? "WheelUp" : "WheelDown");
        public bool Seen(string b) => seen.Contains(b);
        public int Chatter(string b) => chatter.TryGetValue(b, out var n) ? n : 0;
        public int Presses(string b) => presses.TryGetValue(b, out var n) ? n : 0;
        public IEnumerable<string> Chattering => chatter.Where(kv => kv.Value > 0).Select(kv => kv.Key);
        public void Reset() { seen.Clear(); lastUp.Clear(); chatter.Clear(); presses.Clear(); }
    }
}
