using System.Reflection;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Models.Plugins;

[TestFixture]
public class PluginCompatibilityTests
{
    private static AssemblyName Ref(string name, Version version) => new() { Name = name, Version = version };

    [Test]
    public void GetWarnings_CompatibleReferences_ReturnsEmpty()
    {
        var references = new[]
        {
            Ref("Metasia.Editor.Plugin", PluginApi.Current),
            Ref("Metasia.Core", typeof(Metasia.Core.Objects.TimelineObject).Assembly.GetName().Version!),
            Ref("Metasia.Editor.Abstractions", typeof(Metasia.Editor.Abstractions.Hosting.IEditorHostContext).Assembly.GetName().Version!),
            Ref("Avalonia", new Version(typeof(Avalonia.Controls.Control).Assembly.GetName().Version!.Major, 9, 9, 9)),
            Ref("Some.Other.Library", new Version(1, 0, 0, 0)),
        };

        Assert.That(PluginCompatibility.GetWarnings(references), Is.Empty);
    }

    [Test]
    public void GetWarnings_IncompatiblePluginApi_ReturnsWarning()
    {
        var references = new[]
        {
            Ref("Metasia.Editor.Plugin", new Version(0, 1, 0, 0)),
        };

        var warnings = PluginCompatibility.GetWarnings(references);

        Assert.That(warnings, Has.Count.EqualTo(1));
        Assert.That(warnings[0], Does.Contain("プラグインAPIの版が一致しません"));
    }

    [Test]
    public void GetWarnings_IncompatibleCore_ReturnsWarning()
    {
        var hostCore = typeof(Metasia.Core.Objects.TimelineObject).Assembly.GetName().Version!;
        var references = new[]
        {
            Ref("Metasia.Core", new Version(hostCore.Major, hostCore.Minor + 1, 0, 0)),
        };

        var warnings = PluginCompatibility.GetWarnings(references);

        Assert.That(warnings, Has.Some.Contains("Metasia.Coreの版が一致しません"));
    }

    [Test]
    public void GetWarnings_IncompatibleAbstractions_ReturnsWarning()
    {
        var hostVersion = typeof(Metasia.Editor.Abstractions.Hosting.IEditorHostContext).Assembly.GetName().Version!;
        var references = new[]
        {
            Ref("Metasia.Editor.Abstractions", new Version(0, 0, 0, 0)),
        };

        var warnings = PluginCompatibility.GetWarnings(references);

        Assert.That(warnings, Has.Some.Contains("Metasia.Editor.Abstractionsの版が一致しません"));
    }

    [Test]
    public void GetWarnings_IncompatibleAvaloniaMajor_ReturnsWarning()
    {
        var hostMajor = typeof(Avalonia.Controls.Control).Assembly.GetName().Version!.Major;
        var references = new[]
        {
            Ref("Avalonia", new Version(hostMajor + 1, 0, 0, 0)),
        };

        var warnings = PluginCompatibility.GetWarnings(references);

        Assert.That(warnings, Has.Some.Contains("Avaloniaのメジャー版が一致しません"));
    }

    [Test]
    public void GetWarnings_IncompatiblePluginApi_DoesNotDuplicateAvaloniaWarning()
    {
        var references = new[]
        {
            Ref("Metasia.Editor.Plugin", new Version(0, 1, 0, 0)),
            Ref("Avalonia", new Version(typeof(Avalonia.Controls.Control).Assembly.GetName().Version!.Major + 1, 0, 0, 0)),
        };

        var warnings = PluginCompatibility.GetWarnings(references);

        Assert.That(warnings, Has.Count.EqualTo(1));
        Assert.That(warnings[0], Does.Contain("プラグインAPIの版が一致しません"));
    }

    [Test]
    public void GetBundledHostDuplicateWarning_ThreePartVersion_MatchesFourPartHostVersion()
    {
        var host = new Dictionary<string, Version?>
        {
            ["Metasia.Core"] = new Version(0, 8, 0, 0),
        };

        var warning = PluginCompatibility.GetBundledHostDuplicateWarning(
            "Metasia.Core.dll",
            new AssemblyName("Metasia.Core") { Version = new Version(0, 8, 0) },
            host);

        Assert.That(warning, Is.Null);
    }

    [Test]
    public void GetWarnings_NoReferences_ReturnsEmpty()
    {
        Assert.That(PluginCompatibility.GetWarnings([]), Is.Empty);
    }

    [Test]
    public void GetBundledHostDuplicateWarning_DifferentVersion_ReturnsWarning()
    {
        var host = new Dictionary<string, Version?>
        {
            ["Metasia.Core"] = new Version(0, 8, 0, 0),
        };

        var warning = PluginCompatibility.GetBundledHostDuplicateWarning(
            "Metasia.Core.dll",
            new AssemblyName("Metasia.Core") { Version = new Version(0, 7, 0, 0) },
            host);

        Assert.That(warning, Does.Contain("Metasia.Core.dll"));
        Assert.That(warning, Does.Contain("0.7.0.0"));
        Assert.That(warning, Does.Contain("0.8.0.0"));
    }

    [Test]
    public void GetBundledHostDuplicateWarning_SameVersion_ReturnsNull()
    {
        var host = new Dictionary<string, Version?>
        {
            ["Metasia.Core"] = new Version(0, 8, 0, 0),
        };

        var warning = PluginCompatibility.GetBundledHostDuplicateWarning(
            "Metasia.Core.dll",
            new AssemblyName("Metasia.Core") { Version = new Version(0, 8, 0, 0) },
            host);

        Assert.That(warning, Is.Null);
    }

    [Test]
    public void GetBundledHostDuplicateWarning_NotHostAssembly_ReturnsNull()
    {
        var host = new Dictionary<string, Version?>
        {
            ["Metasia.Core"] = new Version(0, 8, 0, 0),
        };

        var warning = PluginCompatibility.GetBundledHostDuplicateWarning(
            "Other.dll",
            new AssemblyName("Other") { Version = new Version(1, 0, 0, 0) },
            host);

        Assert.That(warning, Is.Null);
    }
}
