using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using System;
using System.Globalization;

namespace Metasia.Editor.Controls
{
    /// <summary>
    /// タイムラインのルーラー（時間目盛り）を描画するコントロール。
    /// テーマ（ダーク/ライト）に応じて前景色を自動的に調整します。
    /// </summary>
    public class TimeRulerControl : Control
    {
        public static readonly StyledProperty<double> FramePerDIPProperty =
            AvaloniaProperty.Register<TimeRulerControl, double>(nameof(FramePerDIP), 10.0);

        public double FramePerDIP
        {
            get => GetValue(FramePerDIPProperty);
            set => SetValue(FramePerDIPProperty, value);
        }

        public static readonly StyledProperty<int> FrameRateProperty =
            AvaloniaProperty.Register<TimeRulerControl, int>(nameof(FrameRate), 60);

        public int FrameRate
        {
            get => GetValue(FrameRateProperty);
            set => SetValue(FrameRateProperty, value);
        }

        public static readonly StyledProperty<IBrush?> ForegroundProperty =
            AvaloniaProperty.Register<TimeRulerControl, IBrush?>(nameof(Foreground), null);

        public IBrush? Foreground
        {
            get => GetValue(ForegroundProperty);
            set => SetValue(ForegroundProperty, value);
        }

        /// <summary>
        /// テキストラベル間の最小間隔（ピクセル）。
        /// 実際の文字幅がこれより広い場合は、重ならないようさらに粗い間隔を選びます。
        /// </summary>
        public static readonly StyledProperty<double> MinTextIntervalProperty =
            AvaloniaProperty.Register<TimeRulerControl, double>(nameof(MinTextInterval), 80.0);

        public double MinTextInterval
        {
            get => GetValue(MinTextIntervalProperty);
            set => SetValue(MinTextIntervalProperty, value);
        }

        /// <summary>
        /// 目盛り線間の最小間隔（ピクセル）。
        /// </summary>
        public static readonly StyledProperty<double> MinTickIntervalProperty =
            AvaloniaProperty.Register<TimeRulerControl, double>(nameof(MinTickInterval), 10.0);

        public double MinTickInterval
        {
            get => GetValue(MinTickIntervalProperty);
            set => SetValue(MinTickIntervalProperty, value);
        }

        private const double LabelFontSize = 12.0;

        static TimeRulerControl()
        {
            AffectsRender<TimeRulerControl>(FramePerDIPProperty);
            AffectsRender<TimeRulerControl>(FrameRateProperty);
            AffectsRender<TimeRulerControl>(ForegroundProperty);
            AffectsRender<TimeRulerControl>(MinTextIntervalProperty);
            AffectsRender<TimeRulerControl>(MinTickIntervalProperty);
        }

        public TimeRulerControl()
        {
            // テーマ変更時に再描画
            ActualThemeVariantChanged += OnActualThemeVariantChanged;
        }

        private void OnActualThemeVariantChanged(object? sender, EventArgs e)
        {
            InvalidateVisual();
        }

        /// <summary>
        /// 現在のテーマに応じた前景色を取得します。
        /// Foreground プロパティが明示的に設定されている場合はその値を、
        /// そうでない場合はテーマに応じた色（ダーク時は白、ライト時は黒）を返します。
        /// </summary>
        private IBrush GetEffectiveForeground()
        {
            if (Foreground != null)
            {
                return Foreground;
            }

            // テーマに応じたデフォルト色
            var isDark = ActualThemeVariant == ThemeVariant.Dark;
            return isDark ? Brushes.White : Brushes.Black;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var width = Bounds.Width;
            var height = Bounds.Height;

            // 背景
            context.FillRectangle(Brushes.Transparent, new Rect(0, 0, width, height));

            var framePerDIP = FramePerDIP;
            var frameRate = FrameRate;
            if (framePerDIP <= 0 || frameRate <= 0 || width <= 0) return;

            // 1秒あたりの幅
            double pixelsPerSecond = frameRate * framePerDIP;

            var effectiveForeground = GetEffectiveForeground();
            var penMain = new Pen(effectiveForeground, 1);
            var penSub = new Pen(effectiveForeground, 0.5);
            var textBrush = effectiveForeground;
            var typeface = new Typeface(FontFamily.Default);

            // 1. 最小目盛り間隔(tickInterval)を決定
            double tickInterval = TimeRulerLayout.SelectTickInterval(pixelsPerSecond, MinTickInterval);

            // 2. ラベル表示間隔(labelInterval)を決定
            // ラベルの実測幅から必要な間隔を求めるため、拡大率が小さくても文字が重ならない
            double visibleSeconds = width / pixelsPerSecond;
            double labelInterval = TimeRulerLayout.SelectLabelInterval(
                tickInterval,
                pixelsPerSecond,
                MinTextInterval,
                visibleSeconds,
                (format, seconds) => MeasureLabelWidth(TimeRulerLayout.FormatTime(seconds, format), typeface, textBrush));

            var labelFormat = TimeRulerLayout.GetTimeFormat(labelInterval);
            int ticksPerLabel = Math.Max(1, (int)Math.Round(labelInterval / tickInterval));

            // 決定された間隔に基づいて描画
            double totalSecondsWidth = width / pixelsPerSecond;
            int maxTickIndex = (int)(totalSecondsWidth / tickInterval) + 1;

            for (int i = 0; i <= maxTickIndex; i++)
            {
                double seconds = i * tickInterval;
                double x = seconds * pixelsPerSecond;
                if (x > width) break;

                if (i % ticksPerLabel == 0)
                {
                    // メイン目盛り
                    context.DrawLine(penMain, new Point(x, height), new Point(x, height - 20));

                    // 時間テキスト
                    var timeText = TimeRulerLayout.FormatTime(seconds, labelFormat);
                    var formattedText = new FormattedText(
                        timeText,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        LabelFontSize,
                        textBrush
                    );

                    // 中央揃え
                    double textX = x - (formattedText.Width / 2);
                    if (textX < 0) textX = 0; // 左端補正

                    context.DrawText(formattedText, new Point(textX, 5));
                }
                else
                {
                    // サブ目盛り
                    context.DrawLine(penSub, new Point(x, height), new Point(x, height - 10));
                }
            }
        }

        private static double MeasureLabelWidth(string text, Typeface typeface, IBrush textBrush)
        {
            var formattedText = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                LabelFontSize,
                textBrush);
            return formattedText.Width;
        }
    }
}
