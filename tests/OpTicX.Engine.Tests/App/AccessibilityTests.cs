using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using OpTicX.App.Controls;
using Xunit;

public class AccessibilityTests
{
    static string Spoken(System.Windows.UIElement e) => UIElementAutomationPeer.CreatePeerForElement(e).GetName();

    [Fact] public void Drawn_controls_speak_their_values()
    {
        Sta.Run(() =>
        {
            var ring = new RingGauge { Label = "62 %", Caption = "CPU" };
            Assert.Equal("62 % CPU", Spoken(ring));
            AutomationProperties.SetName(ring, "Procesador");
            Assert.Equal("Procesador: 62 % CPU", Spoken(ring));

            var line = new Sparkline { Points = new List<double> { 50, 70, 60 } };
            AutomationProperties.SetName(line, "FPS");
            Assert.StartsWith("FPS: 3", Spoken(line));
            Assert.Contains("60", Spoken(line));

            var risk = new RiskBadge { Risk = "high" };
            risk.Text = "Riesgo alto"; // the resource lookup needs the app's dictionaries
            Assert.Equal("Riesgo alto", Spoken(risk));
        });
    }

    [Fact] public void Muted_notices_still_show_errors()
    {
        Sta.Run(() =>
        {
            var host = new ToastHost();
            ToastHost.Muted = true;
            try
            {
                host.Show("Aplicado", ToastKind.Success);
                Assert.Equal(System.Windows.Visibility.Collapsed, host.Visibility);
                host.Show("Falló", ToastKind.Error);
                Assert.Equal(System.Windows.Visibility.Visible, host.Visibility);
                Assert.Equal("Falló", AutomationProperties.GetName(host));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(host));
            }
            finally { ToastHost.Muted = false; }
        });
    }
}
