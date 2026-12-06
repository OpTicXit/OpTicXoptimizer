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

    // "N funciones" / "1 función": singular key when the count is 1; values[1] (language) only retriggers.
    public class CountLabelConverter : IMultiValueConverter
    {
        public static readonly CountLabelConverter Instance = new CountLabelConverter();
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var n = values[0] is int i ? i : 0;
            var key = n == 1 ? "Prof.Function" : "Prof.Functions";
            return n.ToString(CultureInfo.InvariantCulture) + " " + (Application.Current?.TryFindResource(key) as string ?? key);
        }
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // Profile name plus its state as text (active / selected) for screen readers.
    public class ProfileStateNameConverter : IMultiValueConverter
    {
        public static readonly ProfileStateNameConverter Instance = new ProfileStateNameConverter();
        static string Res(string k) => Application.Current?.TryFindResource(k) as string ?? k;
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var name = Res((string)values[0]);
            if (values.Length > 2 && values[2] is bool a && a) name += ", " + Res("Prof.Active");
            if (values.Length > 3 && values[3] is bool s && s) name += ", " + Res("Prof.Selected");
            return name;
        }
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // "Activar perfil Seguro": action text plus the profile name, so each card's buttons are told apart.
    public class ActionNameConverter : IMultiValueConverter
    {
        public static readonly ActionNameConverter Instance = new ActionNameConverter();
        static string Res(string k) => Application.Current?.TryFindResource(k) as string ?? k;
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) => Res((string)values[0]) + " " + Res((string)values[1]);
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
