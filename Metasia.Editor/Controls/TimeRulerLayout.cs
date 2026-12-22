using System;

namespace Metasia.Editor.Controls
{
    /// <summary>
    /// 時間ルーラーの目盛り間隔とラベル文字列を計算します。
    /// </summary>
    public enum TimeRulerFormat
    {
        SubSeconds,
        Seconds,
        Minutes,
        Hours
    }

    public static class TimeRulerLayout
    {
        /// <summary>隣り合うラベル間に確保する最小の余白（DIP）。</summary>
        public const double LabelGap = 12.0;

        /// <summary>
        /// ラベルは目盛り位置に中央揃えで描くため、左端のラベルが左揃えになった分を含めて
        /// 文字幅の1.5倍を確保します。
        /// </summary>
        public const double LabelWidthFactor = 1.5;

        public static readonly double[] StandardIntervals =
        {
            0.01, 0.025, 0.05,
            0.1, 0.25, 0.5,
            1, 2.5, 5,
            10, 15, 30,
            60, 120, 300, 600, 900, 1800,
            3600, 7200, 10800, 21600, 43200, 86400,
            172800, 259200, 604800
        };

        public static double SelectTickInterval(double pixelsPerSecond, double minTickInterval)
        {
            foreach (var interval in StandardIntervals)
            {
                if (interval * pixelsPerSecond >= minTickInterval)
                {
                    return interval;
                }
            }
            return StandardIntervals[^1];
        }

        public static bool IsIntegerMultiple(double value, double unit)
        {
            if (unit <= 0) return false;
            double ratio = value / unit;
            return Math.Abs(ratio - Math.Round(ratio)) < 1e-6;
        }

        /// <summary>
        /// 目盛り間隔とラベルの実測幅から、ラベルを重ねずに描ける最小の表示間隔を選びます。
        /// </summary>
        public static double SelectLabelInterval(
            double tickInterval,
            double pixelsPerSecond,
            double minTextInterval,
            double visibleSeconds,
            Func<TimeRulerFormat, double, double> measureWidth)
        {
            double labelInterval = tickInterval;
            foreach (var interval in StandardIntervals)
            {
                if (interval < tickInterval) continue;
                if (!IsIntegerMultiple(interval, tickInterval)) continue;

                var format = GetTimeFormat(interval);
                double endSeconds = Math.Max(0, visibleSeconds) + interval;
                double textWidth = Math.Max(
                    measureWidth(format, 0),
                    measureWidth(format, endSeconds));
                double requiredSpacing = Math.Max(minTextInterval, textWidth * LabelWidthFactor + LabelGap);

                if (interval * pixelsPerSecond >= requiredSpacing)
                {
                    labelInterval = interval;
                    break;
                }
            }
            return labelInterval;
        }

        public static TimeRulerFormat GetTimeFormat(double interval)
        {
            if (interval < 1.0 || Math.Abs(interval - Math.Round(interval)) > 1e-9)
            {
                return TimeRulerFormat.SubSeconds;
            }
            if (interval < 60.0) return TimeRulerFormat.Seconds;
            if (interval < 3600.0) return TimeRulerFormat.Minutes;
            return TimeRulerFormat.Hours;
        }

        public static string FormatTime(double seconds, double labelInterval)
        {
            return FormatTime(seconds, GetTimeFormat(labelInterval));
        }

        public static string FormatTime(double seconds, TimeRulerFormat format)
        {
            if (double.IsNaN(seconds) || seconds < 0)
            {
                seconds = 0;
            }

            return format switch
            {
                TimeRulerFormat.SubSeconds => FormatSubSeconds(seconds),
                TimeRulerFormat.Seconds => FormatSeconds(seconds),
                TimeRulerFormat.Minutes => FormatMinutes(seconds),
                TimeRulerFormat.Hours => FormatHours(seconds),
                _ => FormatSeconds(seconds)
            };
        }

        private static (long Hours, long Minutes, long Seconds) SplitSeconds(long totalSeconds)
        {
            long hours = totalSeconds / 3600;
            long minutes = (totalSeconds / 60) % 60;
            long seconds = totalSeconds % 60;
            return (hours, minutes, seconds);
        }

        private static string FormatSubSeconds(double seconds)
        {
            long totalCentiseconds = (long)Math.Round(seconds * 100.0, MidpointRounding.AwayFromZero);
            long centiseconds = totalCentiseconds % 100;
            var (hours, minutes, secs) = SplitSeconds(totalCentiseconds / 100);

            if (hours > 0)
            {
                return $"{hours}:{minutes:D2}:{secs:D2}.{centiseconds:D2}";
            }
            if (minutes > 0)
            {
                return $"{minutes}:{secs:D2}.{centiseconds:D2}";
            }
            return $"{secs}.{centiseconds:D2}";
        }

        private static string FormatSeconds(double seconds)
        {
            var (hours, minutes, secs) = SplitSeconds((long)Math.Floor(seconds + 1e-6));
            if (hours > 0)
            {
                return $"{hours}:{minutes:D2}:{secs:D2}";
            }
            return $"{minutes}:{secs:D2}";
        }

        private static string FormatMinutes(double seconds)
        {
            long totalMinutes = (long)Math.Floor(seconds + 1e-6) / 60;
            if (totalMinutes >= 60)
            {
                return $"{totalMinutes / 60}:{totalMinutes % 60:D2}";
            }
            return $"{totalMinutes}m";
        }

        private static string FormatHours(double seconds)
        {
            long totalHours = (long)Math.Floor(seconds + 1e-6) / 3600;
            return $"{totalHours}h";
        }
    }
}
