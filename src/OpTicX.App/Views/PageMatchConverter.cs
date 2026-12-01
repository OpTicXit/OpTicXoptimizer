using System;
using System.Globalization;
using System.Windows.Data;

namespace OpTicX.App.Views
{
    // True when the current page equals the button's page; drives the active menu entry.
    public class PageMatchConverter : IMultiValueConverter
    {
        public static readonly PageMatchConverter Instance = new PageMatchConverter();
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) => Equals(values[0], values[1]);
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
