using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OpTicX.App.Views
{
    // Resolves a string-resource key; the second binding (language) only forces re-evaluation on language change.
    public class ResourceKeyConverter : IMultiValueConverter
    {
        public static readonly ResourceKeyConverter Instance = new ResourceKeyConverter();
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is string key ? Application.Current?.TryFindResource(key) as string ?? key : "";
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
