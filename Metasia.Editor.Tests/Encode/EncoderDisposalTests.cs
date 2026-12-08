using Metasia.Core.Encode;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Tests.Models.Media;
using SkiaSharp;

namespace Metasia.Editor.Tests.Encode
{
    [TestFixture]
    public class EncoderDisposalTests
    {
        /// <summary>
        /// 共有の MediaAccessorRouter を EncodeRequest の Image/Video/Audio に渡したエンコーダーを
        /// Dispose しても、router は破棄されず SettingsChanged による優先順位変更が反映され続けることを確認する。
        /// </summary>
        [Test]
        public async Task Dispose_DoesNotDisposeSharedRouter_SettingsChangedStillApplies()
        {
            var settingsService = new MediaAccessorRouterTests.FakeSettingsService();
            var router = new MediaAccessorRouter(settingsService);
            var accessorA = new MediaAccessorRouterTests.DualAccessor(imageSuccessful: true, videoSuccessful: true);
            var accessorB = new MediaAccessorRouterTests.DualAccessor(imageSuccessful: true, videoSuccessful: true);

            router.RegisterAccessor("plugin.a", "Plugin A", accessorA);
            router.RegisterAccessor("plugin.b", "Plugin B", accessorB);
            router.ApplyPriorityOrder(["plugin.a", "plugin.b"]);

            var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));
            var timeline = CreateTimelineWithLastFrame(120);
            var encoder = new MinimalEncoder();
            encoder.Initialize(new EncodeRequest(
                project.Info,
                timeline,
                project.Timelines,
                router,
                router,
                router,
                ".",
                "out.mp4"));

            encoder.Dispose();

            settingsService.CurrentSettings.Editor.MediaAccessorPriorityOrder = ["plugin.b", "plugin.a"];
            settingsService.RaiseSettingsChanged();

            var image = await router.GetImageAsync("missing.file");

            Assert.That(image.IsSuccessful, Is.True);
            Assert.That(accessorB.ImageCallCount, Is.EqualTo(1));
            Assert.That(accessorA.ImageCallCount, Is.EqualTo(0));
        }

        private static TimelineObject CreateTimelineWithLastFrame(int lastFrame)
        {
            var timeline = new TimelineObject("timeline");
            var layer = new LayerObject();
            var clip = new ImageObject
            {
                StartFrame = 0,
                EndFrame = lastFrame,
                ImagePath = MediaPath.CreateFromPath(".", "image.png")
            };

            layer.Objects.Add(clip);
            timeline.Layers.Add(layer);
            return timeline;
        }

        private sealed class MinimalEncoder : EncoderBase
        {
            public override double ProgressRate { get; protected set; }
            public override event EventHandler<EventArgs> StatusChanged = delegate { };
            public override event EventHandler<EventArgs> EncodeStarted = delegate { };
            public override event EventHandler<EventArgs> EncodeCompleted = delegate { };
            public override event EventHandler<EventArgs> EncodeFailed = delegate { };

            public override void CancelRequest()
            {
            }

            public override void Start()
            {
            }
        }
    }
}
