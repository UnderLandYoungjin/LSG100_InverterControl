using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LSG100_InverterControl.Converters
{
    public class BoolToColorConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) =>
            value is bool b && b
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A6E3A1"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F38BA8"));
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    public class StateToColorConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            if (value is Models.InverterState s)
                return s switch
                {
                    Models.InverterState.RunningForward => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A6E3A1")),
                    Models.InverterState.RunningReverse => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#89B4FA")),
                    Models.InverterState.Stopped => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F9E2AF")),
                    Models.InverterState.Error => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F38BA8")),
                    _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6C7086"))
                };
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6C7086"));
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    public class FrequencyToWidthConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type t, object p, CultureInfo c)
        {
            if (values.Length == 2 && values[0] is double freq && values[1] is double w && w > 0)
                return Math.Clamp(freq / 60.0, 0, 1) * w;
            return 0.0;
        }
        public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>
    /// 값(0~Max) → 아크 각도(도) 변환. ConverterParameter="최대값" (기본 60)
    /// 270도 아크 기준으로 비율 계산
    /// </summary>
    public class ValueToAngleConverter : IValueConverter
    {
        public object Convert(object value, Type t, object parameter, CultureInfo c)
        {
            double val = value is double d ? d : 0;
            double max = 60;
            if (parameter is string s && double.TryParse(s, out double m)) max = m;
            double ratio = Math.Clamp(val / max, 0, 1);
            return ratio * 270.0; // 270도 아크
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }

    /// <summary>
    /// 값(0~Max) → StrokeDashArray 오프셋 변환. 아크 게이지용.
    /// ConverterParameter 형식:
    ///   "최대값"          → 예: "60"      (보정값은 기본 35.5)
    ///   "최대값,보정값"    → 예: "60,35.5" (직접 지정)
    /// 
    /// 보정값(totalDashUnits)을 조절하면 아크 채움 비율이 변합니다.
    ///   - 값을 줄이면 → 아크가 더 많이 채워짐
    ///   - 값을 늘리면 → 아크가 덜 채워짐
    /// </summary>
    public class ValueToStrokeDashConverter : IValueConverter
    {
        public object Convert(object value, Type t, object parameter, CultureInfo c)
        {
            double val = value is double d ? d : 0;
            double max = 60;
            double totalDashUnits = 35.5; // 기본 보정값

            // ConverterParameter 파싱: "최대값" 또는 "최대값,보정값"
            if (parameter is string s)
            {
                string[] parts = s.Split(',');
                if (parts.Length >= 1 && double.TryParse(parts[0].Trim(), out double m))
                    max = m;
                if (parts.Length >= 2 && double.TryParse(parts[1].Trim(), out double dash))
                    totalDashUnits = dash;
            }

            double ratio = Math.Clamp(val / max, 0, 1);
            double filled = ratio * totalDashUnits;
            double gap = totalDashUnits - filled + 5;

            return new DoubleCollection { filled, gap };
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}