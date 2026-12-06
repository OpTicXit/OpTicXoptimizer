using System.Windows;

namespace OpTicX.App.Controls
{
    // Every animation checks this: no motion when Windows has client-area animation off.
    public static class Motion
    {
        public static bool Enabled => SystemParameters.ClientAreaAnimation;
    }
}
