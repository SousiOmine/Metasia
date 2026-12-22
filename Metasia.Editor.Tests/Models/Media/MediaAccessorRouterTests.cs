using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Media;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Services;

namespace Metasia.Editor.Tests.Models.Media
{
    [TestFixture]
    public class MediaAccessorRouterTests
    {
        [Test]
        public async Task ApplyPriorityOrder_AffectsImageAndVideoRouting()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: true, videoSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.ApplyPriorityOrder(["plugin.b", "plugin.a"]);

            var image = await router.GetImageAsync("missing.file");
            var video = await router.GetImageAsync("missing.file", TimeSpan.Zero);

            Assert.That(image.IsSuccessful, Is.True);
            Assert.That(video.IsSuccessful, Is.True);
            Assert.That(accessorB.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorB.VideoByTimeCallCount, Is.EqualTo(1));
            Assert.That(accessorA.ImageCallCount, Is.EqualTo(0));
            Assert.That(accessorA.VideoByTimeCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ApplyPriorityOrder_AppendsUnconfiguredAccessorsInRegistrationOrder()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: true, videoSuccessful: true);
            var accessorC = new DualAccessor(imageSuccessful: false, videoSuccessful: false);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.RegisterAccessor("plugin.c", "Plugin C", accessorC);
            router.ApplyPriorityOrder(["plugin.c"]);

            var image = await router.GetImageAsync("missing.file");

            Assert.That(image.IsSuccessful, Is.True);
            Assert.That(accessorC.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorA.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorB.ImageCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ApplyPriorityOrder_DeduplicatesAndIgnoresUnknownIds()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: true, videoSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.ApplyPriorityOrder(["unknown.id", "plugin.b", "plugin.b"]);

            var image = await router.GetImageAsync("missing.file");

            Assert.That(image.IsSuccessful, Is.True);
            Assert.That(accessorB.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorA.ImageCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task Constructor_RegistersStdInput()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var infos = router.GetRegisteredAccessorInfos();

            Assert.That(infos.Any(x => x.Id == MediaAccessorRouter.StdInputAccessorId), Is.True);
        }

        [Test]
        public async Task UnregisterWhileReading_ContinuesWithSnapshot()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var blocking = new BlockingImageAccessor();
            router.RegisterAccessor("plugin.blocking", "Blocking Plugin", blocking);

            var task = router.GetImageAsync("missing.file");
            await blocking.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            router.UnregisterAccessor("plugin.blocking");
            router.RegisterAccessor("plugin.other", "Other Plugin", new DualAccessor(imageSuccessful: true, videoSuccessful: true));
            router.ApplyPriorityOrder(["plugin.other"]);
            blocking.Continue.TrySetResult(true);

            var result = await task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.That(result.IsSuccessful, Is.False);
            Assert.That(router.Accessors.Any(x => ReferenceEquals(x, blocking)), Is.False);
        }

        [Test]
        public async Task GetAudioAsync_NoAudioAccessor_ReturnsUnsuccessful()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessor = new DualAccessor(imageSuccessful: true, videoSuccessful: true, audioSuccessful: false);

            router.RegisterAccessor("plugin.test", "Test Plugin", accessor);

            var result = await router.GetAudioAsync("test.mp3");

            Assert.That(result.IsSuccessful, Is.False);
            Assert.That(result.Chunk, Is.Null);
            Assert.That(result.ErrorMessage, Does.Contain("Test Plugin"));
            Assert.That(accessor.AudioCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAudioAsync_WithSuccessfulAccessor_ReturnsSuccessful()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false, audioSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: false, videoSuccessful: false, audioSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.ApplyPriorityOrder(["plugin.b", "plugin.a"]);

            var result = await router.GetAudioAsync("test.mp3");

            Assert.That(result.IsSuccessful, Is.True);
            Assert.That(result.Chunk, Is.Not.Null);
            Assert.That(accessorB.AudioCallCount, Is.EqualTo(1));
            Assert.That(accessorA.AudioCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ApplyPriorityOrder_AffectsAudioRouting()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false, audioSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: false, videoSuccessful: false, audioSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.ApplyPriorityOrder(["plugin.b", "plugin.a"]);

            var result = await router.GetAudioAsync("test.mp3");

            Assert.That(result.IsSuccessful, Is.True);
            Assert.That(accessorB.AudioCallCount, Is.EqualTo(1));
            Assert.That(accessorA.AudioCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetAudioAsync_PassesStartTimeAndDuration()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessor = new AudioAccessorWithParams();

            router.RegisterAccessor("plugin.test", "Test Plugin", accessor);

            var result = await router.GetAudioAsync("test.mp3", TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));

            Assert.That(accessor.LastPath, Is.EqualTo("test.mp3"));
            Assert.That(accessor.LastStartTime, Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(accessor.LastDuration, Is.EqualTo(TimeSpan.FromSeconds(10)));
        }

        [Test]
        public async Task SettingsChanged_ReordersAccessors()
        {
            var settingsService = new FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new DualAccessor(imageSuccessful: false, videoSuccessful: false);
            var accessorB = new DualAccessor(imageSuccessful: true, videoSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);

            settingsService.CurrentSettings.Editor.MediaAccessorPriorityOrder = ["plugin.b", "plugin.a"];
            settingsService.RaiseSettingsChanged();

            var image = await router.GetImageAsync("missing.file");

            Assert.That(image.IsSuccessful, Is.True);
            Assert.That(accessorB.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorA.ImageCallCount, Is.EqualTo(0));
        }

        private sealed class BlockingImageAccessor : IMediaAccessor, IImageFileAccessor
        {
            public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public async Task<ImageFileAccessorResult> GetImageAsync(string path)
            {
                Started.TrySetResult(true);
                await Continue.Task;
                return new ImageFileAccessorResult { IsSuccessful = false };
            }
        }

        internal sealed class DualAccessor : IMediaAccessor, IImageFileAccessor, IVideoFileAccessor, IAudioFileAccessor
        {
            private readonly bool _imageSuccessful;
            private readonly bool _videoSuccessful;
            private readonly bool _audioSuccessful;

            public int ImageCallCount { get; private set; }
            public int VideoByTimeCallCount { get; private set; }
            public int VideoByFrameCallCount { get; private set; }
            public int AudioCallCount { get; private set; }

            public DualAccessor(bool imageSuccessful, bool videoSuccessful, bool audioSuccessful = false)
            {
                _imageSuccessful = imageSuccessful;
                _videoSuccessful = videoSuccessful;
                _audioSuccessful = audioSuccessful;
            }

            public Task<ImageFileAccessorResult> GetImageAsync(string path)
            {
                ImageCallCount++;
                return Task.FromResult(new ImageFileAccessorResult { IsSuccessful = _imageSuccessful });
            }

            public Task<VideoFileAccessorResult> GetImageAsync(string path, TimeSpan time)
            {
                VideoByTimeCallCount++;
                return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = _videoSuccessful });
            }

            public Task<VideoFileAccessorResult> GetImageAsync(string path, int frame)
            {
                VideoByFrameCallCount++;
                return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = _videoSuccessful });
            }

            public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
            {
                AudioCallCount++;
                return Task.FromResult(new AudioFileAccessorResult { IsSuccessful = _audioSuccessful, Chunk = _audioSuccessful ? new AudioChunk(new AudioFormat(44100, 2), 0) : null });
            }

            public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
            {
                AudioCallCount++;
                return Task.FromResult(new AudioSampleResult { IsSuccessful = _audioSuccessful, Chunk = _audioSuccessful ? new AudioChunk(new AudioFormat(sampleRate, 2), 0) : null });
            }

            public Task<VideoMediaInfoResult?> GetVideoMediaInfoAsync(string path) => Task.FromResult<VideoMediaInfoResult?>(null);

            public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path) => Task.FromResult<AudioMediaInfoResult?>(null);
        }

        internal sealed class FakeSettingsService : ISettingsService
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

            public void RaiseSettingsChanged()
            {
                SettingsChanged?.Invoke();
            }
        }

        private sealed class AudioAccessorWithParams : IMediaAccessor, IAudioFileAccessor
        {
            public string? LastPath { get; private set; }
            public TimeSpan? LastStartTime { get; private set; }
            public TimeSpan? LastDuration { get; private set; }

            public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
            {
                LastPath = path;
                LastStartTime = startTime;
                LastDuration = duration;
                return Task.FromResult(new AudioFileAccessorResult { IsSuccessful = true, Chunk = new AudioChunk(new AudioFormat(44100, 2), 0) });
            }

            public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
            {
                LastPath = path;
                return Task.FromResult(new AudioSampleResult { IsSuccessful = true, Chunk = new AudioChunk(new AudioFormat(sampleRate, 2), 0) });
            }

            public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path) => Task.FromResult<AudioMediaInfoResult?>(null);
        }
    }
}

