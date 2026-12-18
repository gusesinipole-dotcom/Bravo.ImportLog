using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Bravo.ImportLog.Converters;

/// <summary>
/// Преобразует количество записей в пропорциональную ширину колонки (GridLength со звёздами).
/// Используется для диаграммы состава импорта «загружено / пропущено / отклонено».
/// </summary>
public sealed class CountToStarLengthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int count && count > 0)
            return new GridLength(count, GridUnitType.Star);

        return new GridLength(0);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
