using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Styling;

namespace Gyedo.Samples.Playground;

public class LandscapeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string key = value switch { "부산" => "Busan", "서울" => "Seoul", _ => "Jeju" };
        return Application.Current.TryGetResource(key, ThemeVariant.Light, out object brush) ? brush : null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
