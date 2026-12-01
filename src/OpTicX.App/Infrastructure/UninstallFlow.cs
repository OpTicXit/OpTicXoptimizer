using System;

namespace OpTicX.App.Infrastructure
{
    public enum UninstallChoice { RevertAndUninstall, UninstallOnly, Cancel }

    public static class UninstallFlow
    {
        /// <summary>Returns true when uninstalled. <paramref name="tell"/> receives string resource keys.</summary>
        public static bool Run(Func<UninstallChoice> ask, Func<int> revertAll, Action uninstall, Action<string> tell)
        {
            var choice = ask();
            if (choice == UninstallChoice.Cancel) return false;
            if (choice == UninstallChoice.RevertAndUninstall && revertAll() != 0) tell("Uninstall.RevertFailed");
            try { uninstall(); }
            catch (Exception) { tell("Uninstall.Error"); return false; }
            tell("Uninstall.Done");
            return true;
        }
    }
}
