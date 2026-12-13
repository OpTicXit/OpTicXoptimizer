using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    // (badges, page) -> the badge text of that menu row, "" when it has none.
    public class BadgeConverter : IMultiValueConverter
    {
        public static readonly BadgeConverter Instance = new BadgeConverter();
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is IReadOnlyDictionary<Page, string> d && values[1] is Page p && d.TryGetValue(p, out var t) ? t : "";
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
