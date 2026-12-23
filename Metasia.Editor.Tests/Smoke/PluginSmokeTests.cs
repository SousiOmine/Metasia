using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Encode;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Models;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Models.ProjectGenerate;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Moq;
using SkiaSharp;

namespace Metasia.Editor.Tests.Smoke
{
    /// <summary>
    /// FFmpegPlugin を入れた環境で task smoke:plugin から実行する結合確認。
    /// 通常のテスト実行からは TestCategory=PluginSmoke を除外する。
    /// </summary>
    [TestFixture]
    [Category("PluginSmoke")]
    [NonParallelizable]
    public class PluginSmokeTests
    {
        private const int Framerate = 30;
        private const int ClipFrameCount = 30;
        private const int ProjectWidth = 320;
        private const int ProjectHeight = 240;

        [Test]
        public async Task Export_ShortProject_ProducesExpectedLength()
        {
            string? pluginDirectory = FindPluginDirectory();
            if (pluginDirectory is null)
            {
                Assert.Ignore($"FFmpegPlugin.dll が見つかりません。{MetasiaPaths.UserPluginsDirectory} へ配置してください。");
            }

            string? ffmpegPath = FindExecutable("ffmpeg", pluginDirectory);
            string? ffprobePath = FindExecutable("ffprobe", pluginDirectory);
            var missingExecutables = new List<string>();
            if (ffmpegPath is null)
            {
                missingExecutables.Add("ffmpeg");
            }
            if (ffprobePath is null)
            {
                missingExecutables.Add("ffprobe");
            }
            if (missingExecutables.Count > 0)
            {
                Assert.Ignore($"{string.Join("と", missingExecutables)} が見つかりません。プラグインディレクトリ {pluginDirectory} か PATH へ配置してください。");
            }

            PrependToPath(ffmpegPath!);
            PrependToPath(ffprobePath!);
            if (!await CanExecuteAsync(ffmpegPath!) || !await CanExecuteAsync(ffprobePath!))
            {
                Assert.Ignore($"ffmpeg または ffprobe を実行できません。ffmpeg={ffmpegPath} ffprobe={ffprobePath}");
            }

            var loadErrors = new List<PluginLoadError>();
            List<IEditorPlugin> plugins;
            try
            {
                plugins = (await PluginLoader.LoadEditorPluginsAsync(loadErrors.Add)).ToList();
            }
            catch (Exception ex)
            {
                Assert.Fail($"プラグインの読み込みで例外が発生しました: {ex}");
                return;
            }

            var outputPlugins = plugins.OfType<IMediaOutputPlugin>().ToList();
            var ffmpegPlugin = outputPlugins.FirstOrDefault(plugin =>
                    string.Equals(plugin.GetType().Assembly.GetName().Name, "FFmpegPlugin", StringComparison.OrdinalIgnoreCase))
                ?? outputPlugins.FirstOrDefault(plugin => plugin.Name.Contains("FFmpeg", StringComparison.OrdinalIgnoreCase));

            try
            {
                if (ffmpegPlugin is null)
                {
                    var reasons = loadErrors.Count > 0
                        ? string.Join(" / ", loadErrors.Select(error => $"{error.Source}: {error.Message}"))
                        : "読み込まれたプラグインに出力プラグインがありません。";
                    Assert.Fail($"FFmpegPlugin を読み込めませんでした。{reasons}");
                    return;
                }

                var hostContext = new Mock<IEditorHostContext>().Object;
                using var initializationCts = new CancellationTokenSource();
                try
                {
                    await ffmpegPlugin.InitializeAsync(hostContext, initializationCts.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(30));
                }
                catch (TimeoutException)
                {
                    CancelQuietly(initializationCts);
                    Assert.Fail("FFmpegPlugin の初期化が30秒以内に完了しませんでした。");
                    return;
                }
                catch (Exception ex)
                {
                    CancelQuietly(initializationCts);
                    Assert.Fail($"FFmpegPlugin の初期化に失敗しました: {ex}");
                    return;
                }

                var tempRoot = Path.Combine(Path.GetTempPath(), $"metasia-smoke-plugin-{Guid.NewGuid():N}");
                Directory.CreateDirectory(tempRoot);
                try
                {
                    await ExportShortProjectAsync(ffmpegPlugin, tempRoot, ffprobePath!);
                }
                finally
                {
                    TryDeleteDirectory(tempRoot);
                }
            }
            finally
            {
                foreach (var plugin in plugins)
                {
                    await DisposeWithTimeoutAsync(() => plugin.DisposeAsync().AsTask(), $"プラグイン {plugin.GetType().Name}");
                    PluginLoader.UnloadPlugin(plugin);
                }
            }
        }

        private static async Task ExportShortProjectAsync(IMediaOutputPlugin ffmpegPlugin, string tempRoot, string ffprobePath)
        {
            string projectPath = Path.Combine(tempRoot, "smoke.mtpj");
            string outputPath = Path.Combine(tempRoot, "smoke.mp4");
            string imagePath = Path.Combine(tempRoot, "smoke.png");

            using (var bitmap = new SKBitmap(ProjectWidth, ProjectHeight))
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(new SKColor(24, 48, 96));
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Png, 90);
                using var stream = File.Create(imagePath);
                data.SaveTo(stream);
            }

            var projectInfo = new ProjectInfo(Framerate, new SKSize(ProjectWidth, ProjectHeight), 44100, 2);
            var template = new MetasiaProject(projectInfo)
            {
                LastFrame = ClipFrameCount,
            };
            var timeline = new TimelineObject("RootTimeline");

            var textLayer = new LayerObject("layer-text", "Layer Text");
            textLayer.Objects.Add(new Text
            {
                Id = "smoke-text",
                Contents = "Metasia smoke test",
                StartFrame = 0,
                EndFrame = ClipFrameCount - 1,
            });
            timeline.Layers.Add(textLayer);

            var imageLayer = new LayerObject("layer-image", "Layer Image");
            imageLayer.Objects.Add(new ImageObject("smoke-image")
            {
                StartFrame = 0,
                EndFrame = ClipFrameCount - 1,
                ImagePath = new MediaPath([MediaType.Image]) { FileName = "smoke.png" },
            });
            timeline.Layers.Add(imageLayer);

            template.Timelines.Add(timeline);

            ProjectGenerator.CreateProject(projectPath, projectInfo, template);
            var warnings = new List<string>();
            var loadedEditorProject = ProjectSaveLoadManager.Load(projectPath, warnings);
            Assert.That(warnings, Is.Empty, $"テスト用プロジェクトの読み込みで警告がありました: {string.Join(" / ", warnings)}");
            var project = loadedEditorProject.CreateMetasiaProject();
            Assert.That(project.Timelines, Has.Count.EqualTo(1), "テスト用プロジェクトのタイムラインを読み込めませんでした。");
            var loadedTimeline = project.Timelines[0];
            var loadedTexts = loadedTimeline.Layers.SelectMany(layer => layer.Objects).OfType<Text>().ToList();
            var loadedImages = loadedTimeline.Layers.SelectMany(layer => layer.Objects).OfType<ImageObject>().ToList();
            Assert.That(loadedTexts, Has.Count.EqualTo(1), "テスト用プロジェクトのテキストクリップを読み込めませんでした。");
            Assert.That(loadedTexts[0].Contents, Is.EqualTo("Metasia smoke test"));
            Assert.That(loadedImages, Has.Count.EqualTo(1), "テスト用プロジェクトの画像クリップを読み込めませんでした。");

            using var mediaAccessorRouter = new MediaAccessorRouter(new SmokeSettingsService());
            if (ffmpegPlugin is IMediaInputPlugin inputPlugin)
            {
                mediaAccessorRouter.RegisterAccessor(inputPlugin.Identity.Identifier, inputPlugin.Identity.Name, inputPlugin);
            }

            var settings = ffmpegPlugin.CreateSettings();
            IMediaOutputSession? session = null;
            EncoderBase? encoder = null;
            try
            {
                session = ffmpegPlugin.CreateSession(settings);
                encoder = session.CreateEncoderInstance();

                var completed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
                encoder.EncodeCompleted += (_, _) => completed.TrySetResult(null);
                encoder.EncodeFailed += (_, _) => completed.TrySetResult(
                    encoder is IEncoderFailureInfo failure && failure.LastError is not null
                        ? failure.LastError
                        : new InvalidOperationException("エンコードが失敗しました。"));

                encoder.Initialize(new EncodeRequest(
                    project.Info,
                    loadedTimeline,
                    project.Timelines,
                    mediaAccessorRouter,
                    mediaAccessorRouter,
                    mediaAccessorRouter,
                    projectPath,
                    outputPath));
                encoder.Start();

                Exception? failureReason;
                try
                {
                    failureReason = await completed.Task.WaitAsync(TimeSpan.FromSeconds(60));
                }
                catch (TimeoutException)
                {
                    TryCancelEncoder(encoder);
                    await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(5)));
                    Assert.Fail($"60秒以内にエンコードが完了しませんでした。出力={outputPath}");
                    return;
                }

                Assert.That(failureReason, Is.Null, $"短い書き出しに失敗しました: {failureReason}");
                Assert.That(encoder.Status, Is.EqualTo(IEncoder.EncoderState.Completed), "エンコーダーが完了状態になっていません。");

                Assert.That(File.Exists(outputPath), Is.True, $"出力ファイルがありません: {outputPath}");
                Assert.That(new FileInfo(outputPath).Length, Is.GreaterThan(0), $"出力ファイルが空です: {outputPath}");

                var probe = await ProbeOutputAsync(ffprobePath, outputPath);
                double expectedSeconds = ClipFrameCount / (double)Framerate;
                Assert.That(probe.Width, Is.EqualTo(ProjectWidth), "出力の幅がプロジェクトの解像度と一致しません。");
                Assert.That(probe.Height, Is.EqualTo(ProjectHeight), "出力の高さがプロジェクトの解像度と一致しません。");
                Assert.That(probe.DurationSeconds, Is.InRange(expectedSeconds - 0.2, expectedSeconds + 0.2),
                    $"出力の長さが想定と違います: {probe.DurationSeconds.ToString(CultureInfo.InvariantCulture)}秒");

                TestContext.Progress.WriteLine(
                    $"smoke:plugin 成功: プロジェクト={projectPath} 出力={outputPath} 長さ={probe.DurationSeconds.ToString("0.###", CultureInfo.InvariantCulture)}秒");
            }
            finally
            {
                if (encoder is not null)
                {
                    await DisposeWithTimeoutAsync(() =>
                    {
                        encoder.Dispose();
                        return Task.CompletedTask;
                    }, "エンコーダー");
                }
                if (session is not null)
                {
                    await DisposeWithTimeoutAsync(() => session.DisposeAsync().AsTask(), "出力セッション");
                }
            }
        }

        private static string? FindPluginDirectory()
        {
            string[] roots = [MetasiaPaths.AppBundledPluginsDirectory, MetasiaPaths.UserPluginsDirectory];
            foreach (var root in roots)
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                var pluginFile = Directory.EnumerateFiles(root, "FFmpegPlugin.dll", SearchOption.AllDirectories).FirstOrDefault()
                    ?? Directory.EnumerateFiles(root, "*FFmpegPlugin*.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (pluginFile is not null)
                {
                    return Path.GetDirectoryName(pluginFile);
                }
            }

            return null;
        }

        private static string? FindExecutable(string name, string pluginDirectory)
        {
            string fileName = OperatingSystem.IsWindows() ? name + ".exe" : name;
            if (Directory.Exists(pluginDirectory))
            {
                var bundled = Directory.EnumerateFiles(pluginDirectory, fileName, SearchOption.AllDirectories).FirstOrDefault();
                if (bundled is not null)
                {
                    return bundled;
                }
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void PrependToPath(string executablePath)
        {
            if (Path.GetDirectoryName(executablePath) is { Length: > 0 } directory)
            {
                Environment.SetEnvironmentVariable("PATH", directory + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? string.Empty));
            }
        }

        private static async Task<bool> CanExecuteAsync(string executablePath)
        {
            try
            {
                var startInfo = new ProcessStartInfo(executablePath)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
                startInfo.ArgumentList.Add("-version");
                using var process = Process.Start(startInfo);
                if (process is null)
                {
                    return false;
                }

                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
                var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
                try
                {
                    await process.WaitForExitAsync(timeoutCts.Token);
                }
                catch (OperationCanceledException)
                {
                    TryKillProcess(process);
                    return false;
                }

                await Task.WhenAll(stdoutTask, stderrTask);
                return process.ExitCode == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static async Task<OutputProbeResult> ProbeOutputAsync(string ffprobePath, string outputPath)
        {
            Exception? lastError = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return await ProbeOutputOnceAsync(ffprobePath, outputPath);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    await Task.Delay(200);
                }
            }

            throw new InvalidOperationException($"ffprobe で出力を確認できませんでした: {lastError?.Message}", lastError);
        }

        private static async Task<OutputProbeResult> ProbeOutputOnceAsync(string ffprobePath, string outputPath)
        {
            var startInfo = new ProcessStartInfo(ffprobePath)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-show_entries");
            startInfo.ArgumentList.Add("format=duration:stream=width,height");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("json");
            startInfo.ArgumentList.Add(outputPath);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"ffprobe を起動できませんでした: {ffprobePath}");
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                TryKillProcess(process);
                throw new TimeoutException("ffprobe が15秒以内に終了しませんでした。");
            }

            string standardOutput = await stdoutTask;
            string standardError = await stderrTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"ffprobe が失敗しました。終了コード={process.ExitCode} 出力={standardOutput} エラー={standardError}");
            }

            try
            {
                using var document = JsonDocument.Parse(standardOutput);
                var format = document.RootElement.GetProperty("format");
                double duration = double.Parse(format.GetProperty("duration").GetString() ?? string.Empty, CultureInfo.InvariantCulture);
                foreach (var stream in document.RootElement.GetProperty("streams").EnumerateArray())
                {
                    if (stream.TryGetProperty("width", out var widthElement) && stream.TryGetProperty("height", out var heightElement))
                    {
                        return new OutputProbeResult(duration, widthElement.GetInt32(), heightElement.GetInt32());
                    }
                }

                throw new InvalidOperationException($"動画ストリームを確認できませんでした。出力={standardOutput}");
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException($"ffprobe の出力を解釈できませんでした。出力={standardOutput} エラー={standardError}", ex);
            }
        }

        private static void TryCancelEncoder(EncoderBase encoder)
        {
            try
            {
                encoder.CancelRequest();
            }
            catch (Exception ex)
            {
                TestContext.Progress.WriteLine($"エンコーダーのキャンセル要求に失敗しました: {ex.Message}");
            }
        }

        private static void CancelQuietly(CancellationTokenSource cancellationTokenSource)
        {
            try
            {
                cancellationTokenSource.Cancel();
            }
            catch (Exception)
            {
                // 初期化の終了処理で失敗してもスモークテストの結果には影響させない
            }
        }

        private static void TryKillProcess(Process process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception)
            {
                // すでに終了している場合は無視する
            }
        }

        private static async Task DisposeWithTimeoutAsync(Func<Task> dispose, string name)
        {
            try
            {
                await Task.Run(dispose).WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (Exception ex)
            {
                TestContext.Progress.WriteLine($"{name}の破棄に失敗しました: {ex.Message}");
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }
            }
            catch (Exception ex)
            {
                TestContext.Progress.WriteLine($"一時ディレクトリを削除できませんでした: {path} {ex.Message}");
            }
        }

        private sealed record OutputProbeResult(double DurationSeconds, int Width, int Height);

        private sealed class SmokeSettingsService : ISettingsService
        {
            public EditorSettings CurrentSettings { get; private set; } = new();
            public event Action? SettingsChanged;

            public Task LoadAsync() => Task.CompletedTask;
            public Task SaveAsync() => Task.CompletedTask;

            public void UpdateSettings(EditorSettings settings)
            {
                CurrentSettings = settings;
                SettingsChanged?.Invoke();
            }

            public Task UpdateSettingsAsync(EditorSettings settings)
            {
                UpdateSettings(settings);
                return Task.CompletedTask;
            }

            public void UpdateSettingsSilent(EditorSettings settings)
            {
                CurrentSettings = settings;
            }

            public void NotifySettingsChanged()
            {
                SettingsChanged?.Invoke();
            }
        }
    }
}
