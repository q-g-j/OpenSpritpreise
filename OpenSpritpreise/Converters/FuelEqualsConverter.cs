using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace OpenSpritpreise.Converters;

/// Compares the selected fuel of a station with a converter parameter
/// ("E5", "E10" or "Diesel"); used to highlight the matching price tile.
public class FuelEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString() == parameter?.ToString();
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}