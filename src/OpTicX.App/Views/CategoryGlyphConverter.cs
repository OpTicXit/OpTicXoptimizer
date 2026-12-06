using System;
using System.Globalization;
using System.Windows.Data;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public class CategoryGlyphConverter : IValueConverter
    {
        public static readonly CategoryGlyphConverter Instance = new CategoryGlyphConverter();
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => CatalogViewModel.CategoryIcon(value as string);
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
