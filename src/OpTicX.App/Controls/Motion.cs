using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace OpTicX.App.Controls
{
    // Every animation checks this: no motion when Windows has client-area animation off, the user turned it off in Settings, or hardware acceleration is off.
    public static class Motion
    {
        public static bool AppEnabled { get; set; } = true;
        public static bool Enabled => AppEnabled && !Software && SystemParameters.ClientAreaAnimation;

        /// <summary>Hardware acceleration is off for the whole app: every moving pixel would be the processor's work, so nothing moves.</summary>
        public static bool Software => RenderOptions.ProcessRenderMode == System.Windows.Interop.RenderMode.SoftwareOnly;
        /// <summary>For the faint dots behind the page: repeated all over the window they take the processor 15 ms a frame, nearly half of it.</summary>
        public static Visibility Texture => Software ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>The processor draws the screen: a fresh Windows without its graphics driver. Continuous motion would take it from the real work.</summary>
        public static bool DrawnByCpu => RenderCapability.Tier >> 16 < 2 || BasicDisplay();

        /// <summary>A modest PC: nothing that moves without end.</summary>
        public static bool Light { get; } = Infrastructure.Memory.Little || DrawnByCpu;

        // Microsoft's basic driver is always listed under ROOT; under PCI it is driving a real card.
        static bool BasicDisplay()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BasicDisplay\Enum"))
                    return k != null && k.GetValueNames().Any(n => (k.GetValue(n) as string)?.StartsWith("PCI", StringComparison.OrdinalIgnoreCase) == true);
            }
            catch (Exception) { return false; }
        }
    }
}
