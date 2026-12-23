using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Xml;
using Metasia.Editor;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Models;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.ViewModels;
using Metasia.Editor.Views;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Smoke;

[TestFixture]
[NonParallelizable]
public class HeadlessEditorSmokeTests
{
    [AvaloniaTest]
    public async Task MainWindow_CreateProject_RenderFrame_SaveAndReload()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "Metasia-HeadlessSmoke-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        string? previousOverride = MetasiaPaths.AppDataDirectoryOverride;
        IServiceProvider? previousServices = App.Current?.Services;
        MainWindow? window = null;
        ServiceProvider? provider = null;
        try
        {
            MetasiaPaths.AppDataDirectoryOverride = Path.Combine(tempRoot, "appdata");
            var app = (App)Application.Current!;
            window = new MainWindow();
            var services = App.CreateServices(window, null);
            provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
            app.Services = provider;
            MetasiaObjectXmlSerializer.Initialize(provider.GetRequiredService<TypeRegistry>());

            await provider.GetRequiredService<ISettingsService>().LoadAsync();
            window.DataContext = provider.GetRequiredService<MainWindowViewModel>();
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.That(window.IsVisible, Is.True);
            Assert.That(window.DataContext, Is.InstanceOf<MainWindowViewModel>());

            string projectPath = Path.Combine(tempRoot, "headless-smoke.mtpj");
            var lifecycle = provider.GetRequiredService<IProjectLifecycleService>();
            await lifecycle.CreateNewProjectAsync(new NewProjectOptions
            {
                FilePath = projectPath,
                Width = 320,
                Height = 240,
                Framerate = 30,
                AudioSamplingRate = 48000
            });

            var projectState = provider.GetRequiredService<IProjectState>();
            var timeline = projectState.CurrentTimeline;
            Assert.That(timeline, Is.Not.Null);
            var text = new Text
            {
                Id = "smoke-text",
                StartFrame = 0,
                EndFrame = 30,
                Contents = "ヘッドレススモーク"
            };
            var editingService = provider.GetRequiredService<IEditingService>();
            editingService.Edit("ヘッドレススモーク用のテキストを追加", session => session.AddClip(timeline!.Layers[0], text));
            Assert.That(timeline!.Layers[0].Objects.OfType<Text>().Any(x => x.Id == "smoke-text"), Is.True);

            var renderService = provider.GetRequiredService<IRenderService>();
            using (var image = await renderService.RenderFrameAsync(timeline, 0))
            {
                Assert.That(image.Width, Is.EqualTo(320));
                Assert.That(image.Height, Is.EqualTo(240));
            }

            await lifecycle.SaveProjectAsync();
            Assert.That(File.Exists(projectPath), Is.True);

            var warnings = await lifecycle.OpenProjectAsync(projectPath);
            Assert.That(warnings, Is.Empty);
            var reopenedTimeline = projectState.CurrentTimeline;
            Assert.That(reopenedTimeline, Is.Not.Null);
            var reopenedText = reopenedTimeline!.Layers
                .SelectMany(layer => layer.Objects)
                .OfType<Text>()
                .FirstOrDefault(clip => clip.Id == "smoke-text");
            Assert.That(reopenedText, Is.Not.Null);
            Assert.That(reopenedText!.Contents, Is.EqualTo("ヘッドレススモーク"));
        }
        finally
        {
            if (Application.Current is App currentApp)
            {
                currentApp.Services = null;
            }

            if (window is not null && window.IsVisible)
            {
                window.Close();
            }

            if (provider is not null)
            {
                await provider.DisposeAsync();
            }

            var defaultTypeRegistry = new TypeRegistry();
            defaultTypeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
            defaultTypeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IInterpolationLogic).Assembly);
            MetasiaObjectXmlSerializer.Initialize(defaultTypeRegistry);

            if (Application.Current is App restoredApp)
            {
                restoredApp.Services = previousServices;
            }

            MetasiaPaths.AppDataDirectoryOverride = previousOverride;
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, true);
            }
        }
    }
}
