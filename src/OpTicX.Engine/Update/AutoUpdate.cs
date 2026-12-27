using System;

namespace OpTicX.Engine.Update
{
    /// <summary>The daily task: updates the installed app while nobody has it open. Whatever would restart the PC
    /// or change the user's settings is left for the app, which says so first.</summary>
    public static class AutoUpdate
    {
        /// <param name="appOpen">Asked before downloading: an open app shows its own notice.</param>
        /// <param name="addsSettings">With the staged folder: does this version add settings to the profile in use? The app applies them and restarts.</param>
        /// <param name="handOff">Starts the runner that swaps the install folder.</param>
        /// <returns>0 nothing to do, left for the app or handed off; 1 failed (the next day tries again).</returns>
        public static int Run(Func<AvailableUpdate> check, Func<bool> appOpen, Func<AvailableUpdate, string> stage, Func<string, bool> addsSettings, Action<string> handOff, Action<string> log)
        {
            try
            {
                if (appOpen()) { log("auto-update | the app is open"); return 0; }
                var u = check();
                if (u == null) { log("auto-update | up to date"); return 0; }
                var v = u.Version.ToString(3);
                if (u.Restart != RestartNeed.No) { log("auto-update | " + v + " may restart the PC: left for the app"); return 0; }
                var staging = stage(u);
                if (addsSettings(staging)) { log("auto-update | " + v + " adds settings to the profile: left for the app"); return 0; }
                handOff(staging);
                log("auto-update | " + v + " handed off");
                return 0;
            }
            catch (UpdateRejectedException e) { log("auto-update | rejected | " + e.Reason); return 1; }
            catch (Exception e) { log("auto-update | failed | " + e.Message); return 1; }
        }
    }
}
