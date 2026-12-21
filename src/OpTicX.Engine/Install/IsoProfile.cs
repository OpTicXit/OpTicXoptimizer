using System;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;

namespace OpTicX.Engine.Install
{
    // Profile picked in the edition list of the OpTicX ISO: the build script leaves it in the image,
    // the app reads it once at the first sign-in and shows it for review. Nothing is applied from here.
    public static class IsoProfile
    {
        public const string FirstBootArg = "--first-boot";

        public static readonly string DefaultFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Setup", "OpTicX", "profile.txt");

        // "laptop" or "desktop", picked in the installer's menu. Missing when the menu was skipped.
        public static readonly string DefaultUseFile = Path.Combine(Path.GetDirectoryName(DefaultFile), "use.txt");

        /// <returns>True = laptop, false = desktop, null = not picked.</returns>
        public static bool? TakeUse(string file)
        {
            var u = TakeText(file);
            return u == "laptop" ? true : u == "desktop" ? false : (bool?)null;
        }

        /// <returns>The profile id, or null (no file, unknown text). The file goes either way, so the screen shows once.</returns>
        public static string Take(string file)
        {
            var p = TakeText(file);
            return CatalogValidator.KnownProfiles.Contains(p) ? p : null;
        }

        static string TakeText(string file)
        {
            try
            {
                if (file == null || !File.Exists(file)) return null;
                var p = File.ReadAllText(file).Trim().ToLowerInvariant();
                try { File.Delete(file); } catch (Exception) { }
                return p;
            }
            catch (Exception) { return null; }
        }
    }
}
