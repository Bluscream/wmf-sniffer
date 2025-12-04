using System;
using System.Globalization;
using System.Windows.Data;

namespace WmfSniffer.Converters
{
    public class TimeSpanToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is TimeSpan timeSpan)
            {
                if (timeSpan.TotalHours >= 1)
                {
                    return timeSpan.ToString(@"h\:mm\:ss");
                }
                return timeSpan.ToString(@"m\:ss");
            }
            return "--:--";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
