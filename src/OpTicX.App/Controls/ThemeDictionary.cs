using System;
using System.Windows;

namespace OpTicX.App.Controls
{
    /// <summary>For windows that can open without the app's resources (tests, uninstall): brings the dark theme only when the app has none, so a dialog always wears the theme in use.</summary>
    public class ThemeDictionary : ResourceDictionary
    {
        public ThemeDictionary()
        {
            if (Application.Current?.TryFindResource("Bg.Main") == null) MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/OpTicXoptimizer;component/Theme/Theme.xaml") });
        }
    }
}
