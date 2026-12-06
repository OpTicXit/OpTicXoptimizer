using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OpTicX.App.Views
{
    public class BytesToGbConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) =>
            value is long b ? (b / 1073741824.0).ToString("0.#", CultureInfo.InvariantCulture) + " GB" : "\u2014";
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    // Activity kind -> its localized label (resolved when the row is built).
    public class ActivityKindConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) =>
            Application.Current?.TryFindResource("Activity." + value) as string ?? value?.ToString();
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
