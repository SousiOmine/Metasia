using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Models.States;
using SkiaSharp;

namespace Metasia.Editor.Services.Rendering;

/// <summary>
/// <see cref="IRenderService"/>の実装。
/// 現在開いているプロジェクトのタイムラインを、書き出しと同じ<see cref="Compositor"/>で描画する。
/// 描画は同時に1件ずつ実行し、呼び出し側が破棄する新しい画像を返す。
/// </summary>
public sealed class RenderService : IRenderService
{
    private readonly IProjectState _projectState;
    private readonly IImageFileAccessor _imageFileAccessor;
    private readonly IVideoFileAccessor _videoFileAccessor;
    private readonly IRenderSurfaceFactory _surfaceFactory;
    private readonly Func<bool> _isOnUiThread;
    private readonly SemaphoreSlim _renderGate = new(1, 1);

    public RenderService(
        IProjectState projectState,
        IImageFileAccessor imageFileAccessor,
        IVideoFileAccessor videoFileAccessor,
        IRenderSurfaceFactory surfaceFactory,
        Func<bool>? isOnUiThread = null)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(imageFileAccessor);
        ArgumentNullException.ThrowIfNull(videoFileAccessor);
        ArgumentNullException.ThrowIfNull(surfaceFactory);

        _projectState = projectState;
        _imageFileAccessor = imageFileAccessor;
        _videoFileAccessor = videoFileAccessor;
        _surfaceFactory = surfaceFactory;
        _isOnUiThread = isOnUiThread ?? DefaultIsOnUiThread;
    }

    public async Task<SKImage> RenderFrameAsync(
        TimelineObject timeline,
        int frame,
        RenderFrameOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        ArgumentNullException.ThrowIfNull(timeline);
        if (frame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frame), "フレームは0以上である必要があります。");
        }
        ValidateOptionShape(options);
        cancellationToken.ThrowIfCancellationRequested();

        await _renderGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var project = _projectState.CurrentProject
                ?? throw new InvalidOperationException("プロジェクトが開かれていません。");
            var currentProjectInfo = _projectState.CurrentProjectInfo
                ?? throw new InvalidOperationException("プロジェクト情報を取得できません。");
            if (!project.Timelines.Contains(timeline))
            {
                throw new ArgumentException("指定したタイムラインは現在のプロジェクトに含まれていません。", nameof(timeline));
            }

            var projectInfo = new ProjectInfo(
                currentProjectInfo.Framerate,
                currentProjectInfo.Size,
                currentProjectInfo.AudioSamplingRate,
                currentProjectInfo.AudioChannels);
            var (projectWidth, projectHeight) = ResolveProjectResolution(projectInfo);
            var (renderWidth, renderHeight) = ResolveRenderResolution(options, projectWidth, projectHeight);

            var availableTimelines = new Dictionary<string, TimelineObject>(StringComparer.OrdinalIgnoreCase);
            foreach (TimelineObject candidate in project.Timelines)
            {
                if (candidate is not null && !string.IsNullOrWhiteSpace(candidate.Id))
                {
                    availableTimelines[candidate.Id] = candidate;
                }
            }
            if (_projectState.CurrentTimeline is { } currentTimeline && !string.IsNullOrWhiteSpace(currentTimeline.Id))
            {
                availableTimelines[currentTimeline.Id] = currentTimeline;
            }

            string projectPath = project.ProjectPath?.Path ?? string.Empty;
            if (string.IsNullOrEmpty(projectPath) && !string.IsNullOrEmpty(project.ProjectFilePath))
            {
                projectPath = Path.GetDirectoryName(project.ProjectFilePath) ?? string.Empty;
            }

            var compositor = new Compositor();
            return await compositor.RenderFrameAsync(
                timeline,
                frame,
                new SKSize(renderWidth, renderHeight),
                new SKSize(projectWidth, projectHeight),
                _imageFileAccessor,
                _videoFileAccessor,
                projectInfo,
                projectPath,
                imageCache: null,
                surfaceFactory: _surfaceFactory,
                preferRasterOutput: true,
                availableTimelines: availableTimelines,
                cancellationToken: cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _renderGate.Release();
        }
    }

    private static void ValidateOptionShape(RenderFrameOptions? options)
    {
        if (options is null)
        {
            return;
        }

        if (options.Width.HasValue != options.Height.HasValue)
        {
            throw new ArgumentException("WidthとHeightは両方指定するか、両方省略してください。", nameof(options));
        }

        if (options.Width is int width && options.Height is int height && (width <= 0 || height <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "出力解像度の幅と高さは1以上である必要があります。");
        }
    }

    private static (int Width, int Height) ResolveProjectResolution(ProjectInfo projectInfo)
    {
        SKSize size = projectInfo.Size;
        if (!float.IsFinite(size.Width) || !float.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0)
        {
            throw new InvalidOperationException("プロジェクトの解像度が不正です。");
        }

        int width = (int)Math.Round(size.Width);
        int height = (int)Math.Round(size.Height);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("プロジェクトの解像度が不正です。");
        }

        return (width, height);
    }

    private static (int Width, int Height) ResolveRenderResolution(RenderFrameOptions? options, int projectWidth, int projectHeight)
    {
        if (options?.Width is not int width || options.Height is not int height)
        {
            return (projectWidth, projectHeight);
        }

        if (width > projectWidth || height > projectHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "出力解像度はプロジェクト解像度以下である必要があります。");
        }

        return (width, height);
    }

    private void EnsureOnUiThread()
    {
        if (!_isOnUiThread())
        {
            throw new InvalidOperationException("描画APIはUIスレッドから呼び出してください。");
        }
    }

    private static bool DefaultIsOnUiThread()
    {
        // アプリ起動前やヘッドレスのテストではAvaloniaのApplicationが存在しないため、その場合は通す
        return Application.Current is null || Dispatcher.UIThread.CheckAccess();
    }
}
