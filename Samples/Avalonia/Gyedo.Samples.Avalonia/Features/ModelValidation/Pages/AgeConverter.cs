using System.Globalization;
using Avalonia.Data.Converters;

namespace Gyedo.Samples.ModelValidation.Pages;

public sealed class AgeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value?.ToString();
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Stringable<int>.FromString(value as string ?? "");
}
