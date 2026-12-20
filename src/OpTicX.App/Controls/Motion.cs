using System.Windows;

namespace OpTicX.App.Controls
{
    // Every animation checks this: no motion when Windows has client-area animation off or the user turned it off in Settings.
    public static class Motion
    {
        public static bool AppEnabled { get; set; } = true;
        public static bool Enabled => AppEnabled && SystemParameters.ClientAreaAnimation;
    }
}
