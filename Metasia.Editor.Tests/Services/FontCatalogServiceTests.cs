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
}
