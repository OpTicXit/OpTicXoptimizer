using System;
using System.IO;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    public enum BootOutcome { Ok, Fixed, Failed }

    public class BootGuardResult
    {
        public BootOutcome Menu;
        public BootOutcome Recovery;
        public string Detail = ""; // error text, "" when none

        public void Save(string file)
        {
            File.WriteAllText(file, "menu=" + Menu + "\r\nrecovery=" + Recovery + "\r\ndetail=" + (Detail ?? "").Replace('\r', ' ').Replace('\n', ' ') + "\r\n");
        }

        public static BootGuardResult Load(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var r = new BootGuardResult();
                foreach (var line in File.ReadAllLines(file))
                {
                    var i = line.IndexOf('=');
                    if (i < 0) continue;
                    var k = line.Substring(0, i);
                    var v = line.Substring(i + 1);
                    if (k == "menu") r.Menu = (BootOutcome)Enum.Parse(typeof(BootOutcome), v);
                    else if (k == "recovery") r.Recovery = (BootOutcome)Enum.Parse(typeof(BootOutcome), v);
                    else if (k == "detail") r.Detail = v;
                }
                return r;
            }
            catch { return null; }
        }
    }

    // Not a catalog tweak: saves no original and nothing reverts it.
    public static class BootGuard
    {
        public static BootGuardResult Run(ICommandRunner runner, Action<string> log)
        {
            var res = new BootGuardResult();
            var l = log; // a failing log (disk, ACL) must never skip the recovery step
            log = m => { try { l?.Invoke(m); } catch { } };
            try
            {
                var bcd = new BcdChange(new BcdSpec { Element = "bootmenupolicy" }, runner);
                if (bcd.ReadCurrent() == "legacy") { bcd.Write("standard"); res.Menu = BootOutcome.Fixed; }
                else res.Menu = BootOutcome.Ok;
            }
            catch (Exception e) { res.Menu = BootOutcome.Failed; Add(res, e.Message); }
            log("boot-guard | menu | " + res.Menu);

            try
            {
                var r = runner.Run("reagentc.exe", "/enable"); // judged by exit code only: its text is localized
                res.Recovery = r.ExitCode == 0 ? BootOutcome.Ok : BootOutcome.Failed;
                if (r.ExitCode != 0) Add(res, "reagentc exit " + r.ExitCode);
            }
            catch (Exception e) { res.Recovery = BootOutcome.Failed; Add(res, e.Message); }
            log("boot-guard | recovery | " + res.Recovery);
            return res;
        }

        static void Add(BootGuardResult r, string text) { r.Detail = r.Detail.Length == 0 ? text : r.Detail + "; " + text; }
    }
}
