using System.Globalization;
using System.Windows.Data;

namespace GarmentPOS.App.Helpers;

/// <summary>Returns true when a number is greater than zero. Used in XAML triggers, e.g. "customer owes money".</summary>
public class PositiveConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is decimal d ? d > 0 : value is int i && i > 0;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
