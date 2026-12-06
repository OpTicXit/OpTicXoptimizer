using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OpTicX.App.Views
{
    // Localized category name ("Cat.Name.<id>"), falling back to the raw id; the second binding (language) forces re-evaluation.
    public class CategoryLabelConverter : IMultiValueConverter
    {
        public static readonly CategoryLabelConverter Instance = new CategoryLabelConverter();
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is string id ? Application.Current?.TryFindResource("Cat.Name." + id) as string ?? id : "";
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
