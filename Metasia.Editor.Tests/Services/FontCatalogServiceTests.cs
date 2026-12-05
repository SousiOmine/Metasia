using System;
using System.Threading.Tasks;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Services;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class FontCatalogServiceTests
{
    [Test]
    public void RegisterRecentFont_PutsNewestFirstAndRemovesDuplicates()
    {
        var service = new FontCatalogService();

        service.RegisterRecentFont("DejaVu Sans");
        service.RegisterRecentFont("Noto Sans CJK JP");
        service.RegisterRecentFont("DejaVu Sans");

        Assert.That(service.GetRecentFonts(), Is.EqualTo(new[]
        {
            "DejaVu Sans",
            "Noto Sans CJK JP"
        }));
    }

    [Test]
    public void RegisterRecentFont_KeepsAtMostFiveFonts()
    {
        var service = new FontCatalogService();

        for (int i = 1; i <= 7; i++)
        {
            service.RegisterRecentFont($"Font {i}");
        }

        var recentFonts = service.GetRecentFonts();

        Assert.That(recentFonts, Has.Count.EqualTo(FontCatalogService.MaxRecentFonts));
        Assert.That(recentFonts[0], Is.EqualTo("Font 7"));
        Assert.That(recentFonts[4], Is.EqualTo("Font 3"));
    }

    [Test]
    public void RegisterRecentFont_IgnoresBlankNames()
    {
        var service = new FontCatalogService();

        service.RegisterRecentFont(" ");
        service.RegisterRecentFont(string.Empty);

        Assert.That(service.GetRecentFonts(), Is.Empty);
    }

    [Test]
    public void RegisterRecentFont_PersistsToSettings()
    {
        var settings = new FakeSettingsService();
        var service = new FontCatalogService(settings);

        service.RegisterRecentFont("DejaVu Sans");
        service.RegisterRecentFont("Noto Sans CJK JP");

        Assert.That(settings.CurrentSettings.Editor.RecentFonts, Is.EqualTo(new[]
        {
            "Noto Sans CJK JP",
            "DejaVu Sans"
        }));
    }

    [Test]
    public void GetRecentFonts_LoadsFromSettings()
    {
        var settings = new FakeSettingsService();
        settings.CurrentSettings.Editor.RecentFonts = ["Font A", "Font B"];
        var service = new FontCatalogService(settings);

        Assert.That(service.GetRecentFonts(), Is.EqualTo(new[]
        {
            "Font A",
            "Font B"
        }));
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public EditorSettings CurrentSettings { get; private set; } = new();

        public event Action? SettingsChanged;

        public Task LoadAsync() => Task.CompletedTask;

        public Task SaveAsync() => Task.CompletedTask;

        public void UpdateSettings(EditorSettings settings)
        {
            CurrentSettings = settings;
        }

        public Task UpdateSettingsAsync(EditorSettings settings)
        {
            CurrentSettings = settings;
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
