using System;
using System.Globalization;
using System.Windows.Data;

namespace OpTicX.App.Views
{
    /// <summary>True while a width is known and below the parameter.</summary>
    public class NarrowConverter : IValueConverter
    {
        public static readonly NarrowConverter Instance = new NarrowConverter();
        public object Convert(object value, Type t, object limit, CultureInfo c) => value is double w && w > 0 && w < double.Parse((string)limit, CultureInfo.InvariantCulture);
        public object ConvertBack(object value, Type t, object limit, CultureInfo c) => throw new NotSupportedException();
    }
}
