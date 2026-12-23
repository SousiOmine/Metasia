using Avalonia;
using Avalonia.Headless;
using Metasia.Editor;
using Metasia.Editor.Tests.Smoke;
using ReactiveUI.Avalonia;

[assembly: AvaloniaTestApplication(typeof(HeadlessTestAppBuilder))]

namespace Metasia.Editor.Tests.Smoke;

public static class HeadlessTestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = true
            })
            .WithInterFont()
            .UseReactiveUI(rxui => { });
    }
}
