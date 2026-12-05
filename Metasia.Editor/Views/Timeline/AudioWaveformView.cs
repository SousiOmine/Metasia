using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Metasia.Core.Sounds;
using Metasia.Editor.ViewModels.Timeline;

namespace Metasia.Editor.Views.Timeline;

/// <summary>
/// 音声クリップの波形を描画する軽量コントロール。
/// ピークデータを塗りつぶしのポリゴンへ変換して描く。
/// </summary>
public sealed class AudioWaveformView : Control
{
    private static readonly IBrush WaveformBrush = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255));
    private static readonly IPen CenterLinePen = new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 1);

    private AudioWaveformPreviewViewModel? _viewModel;
    private Rect _lastViewport;

    public AudioWaveformView()
    {
        DataContextChanged += OnDataContextChanged;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        _lastViewport = e.EffectiveViewport;
        TryEnsureLoaded();
    }

    private void TryEnsureLoaded()
    {
        if (_lastViewport.Width <= 0 || _lastViewport.Height <= 0)
        {
            return;
        }

        _viewModel?.EnsureLoaded();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as AudioWaveformPreviewViewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            TryEnsureLoaded();
        }

        InvalidateVisual();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AudioWaveformPreviewViewModel.Data)
            or nameof(AudioWaveformPreviewViewModel.StartSeconds)
            or nameof(AudioWaveformPreviewViewModel.DurationSeconds)
            or nameof(AudioWaveformPreviewViewModel.GainVersion))
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        AudioWaveformPreviewViewModel? viewModel = _viewModel;
        AudioWaveformData? data = viewModel?.Data;
        if (viewModel is null || data is null || data.Peaks.Length == 0)
        {
            return;
        }

        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width < 1 || height < 1 || viewModel.DurationSeconds <= 0)
        {
            return;
        }

        double center = height / 2;
        double amplitude = height * 0.45;
        double startSeconds = viewModel.StartSeconds;
        double durationSeconds = viewModel.DurationSeconds;
        double peaksPerSecond = data.PeaksPerSecond;
        int peakCount = data.Peaks.Length;
        var step = Math.Max(1, (int)(width / 2048));
        int lastX = (int)Math.Floor(width);

        var geometry = new StreamGeometry();
        using (StreamGeometryContext geometryContext = geometry.Open())
        {
            var hasPoint = false;

            for (var x = 0; x <= lastX; x += step)
            {
                double time = startSeconds + (x / width) * durationSeconds;
                int index = (int)(time * peaksPerSecond);
                if (index < 0 || index >= peakCount)
                {
                    continue;
                }

                double gain = viewModel.GetGain(x / width);
                double peak = Math.Min(amplitude, Math.Sqrt(data.Peaks[index] / 255.0) * amplitude * gain);
                var point = new Point(x, center - peak);

                if (!hasPoint)
                {
                    geometryContext.BeginFigure(point, true);
                    hasPoint = true;
                }
                else
                {
                    geometryContext.LineTo(point);
                }
            }

            if (!hasPoint)
            {
                return;
            }

            for (int x = lastX - (lastX % step); x >= 0; x -= step)
            {
                double time = startSeconds + (x / width) * durationSeconds;
                int index = (int)(time * peaksPerSecond);
                if (index < 0 || index >= peakCount)
                {
                    continue;
                }

                double gain = viewModel.GetGain(x / width);
                double peak = Math.Min(amplitude, Math.Sqrt(data.Peaks[index] / 255.0) * amplitude * gain);
                geometryContext.LineTo(new Point(x, center + peak));
            }

            geometryContext.EndFigure(true);
        }

        context.DrawGeometry(WaveformBrush, null, geometry);
        context.DrawLine(CenterLinePen, new Point(0, center), new Point(width, center));
    }
}
