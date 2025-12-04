using System;
using System.Globalization;
using System.Windows.Data;

namespace WmfSniffer.Converters
{
    public class BooleanToPlaybackStatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isPlaying)
            {
                return isPlaying ? "Playing" : "Paused";
            }
            return "Stopped";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
