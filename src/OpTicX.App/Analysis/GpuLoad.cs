using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace OpTicX.App.Analysis
{
    /// <summary>A surface that keeps the graphics card drawing it busy while Running is true. Uses a WPF pixel shader; nothing is installed.
    /// On laptops Windows may draw it with the integrated GPU: the recorder only counts a GPU that reports load.</summary>
    public class GpuLoad : Border
    {
        sealed class LoadEffect : ShaderEffect
        {
            public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(LoadEffect), 0);
            public static readonly DependencyProperty SeedProperty = DependencyProperty.Register("Seed", typeof(double), typeof(LoadEffect), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(0)));
            public static readonly DependencyProperty PassesProperty = DependencyProperty.Register("Passes", typeof(double), typeof(LoadEffect), new UIPropertyMetadata(2.0, PixelShaderConstantCallback(1)));
            public LoadEffect()
            {
                PixelShader = new PixelShader { UriSource = new Uri("/OpTicXoptimizer;component/Analysis/load.ps", UriKind.Relative), ShaderRenderMode = ShaderRenderMode.HardwareOnly };
                UpdateShaderValue(InputProperty); UpdateShaderValue(SeedProperty); UpdateShaderValue(PassesProperty);
            }
        }

        public static readonly DependencyProperty RunningProperty = DependencyProperty.Register(nameof(Running), typeof(bool), typeof(GpuLoad),
            new PropertyMetadata(false, (d, e) => ((GpuLoad)d).Switch((bool)e.NewValue)));
        public bool Running { get => (bool)GetValue(RunningProperty); set => SetValue(RunningProperty, value); }

        readonly Stopwatch clock = new Stopwatch(), age = new Stopwatch();
        LoadEffect effect;
        bool on;

        public GpuLoad() { Background = Brushes.White; Unloaded += (s, e) => Switch(false); Loaded += (s, e) => Switch(Running); }

        void Switch(bool run)
        {
            if (run == on) return;
            if (!run) { on = false; CompositionTarget.Rendering -= Frame; Effect = effect = null; return; }
            if (RenderCapability.Tier >> 16 < 2 || !RenderCapability.IsPixelShaderVersionSupported(3, 0)) return; // software drawing would load the CPU instead
            Effect = effect = new LoadEffect(); on = true; clock.Restart(); age.Restart();
            CompositionTarget.Rendering += Frame;
        }

        // Aims at 25-40 ms per frame: heavy for the card, and the window still answers.
        void Frame(object s, EventArgs e)
        {
            if (effect == null) return;
            if (age.Elapsed.TotalSeconds > 90) { Switch(false); return; } // never left running
            var ms = clock.Elapsed.TotalMilliseconds; if (ms < 4) return;
            clock.Restart();
            var p = (double)effect.GetValue(LoadEffect.PassesProperty);
            if (ms < 25 && p < 250) effect.SetValue(LoadEffect.PassesProperty, Math.Min(250, p * 1.05));
            else if (ms > 40) effect.SetValue(LoadEffect.PassesProperty, Math.Max(1, p * 0.8));
            effect.SetValue(LoadEffect.SeedProperty, ((double)effect.GetValue(LoadEffect.SeedProperty) + 0.013) % 6.28);
        }
    }
}
