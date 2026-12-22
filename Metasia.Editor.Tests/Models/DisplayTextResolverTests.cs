using Metasia.Core.Objects.Clips;
using Metasia.Editor.Models;

namespace Metasia.Editor.Tests.Models;

[TestFixture]
public class DisplayTextResolverTests
{
    [Test]
    public void ResolveClipDisplayName_TextClipWithContents_ReturnsContents()
    {
        var clip = new Text { Contents = "こんにちは" };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("こんにちは"));
    }

    [Test]
    public void ResolveClipDisplayName_TextClipWithMultilineContents_JoinsLinesWithSpaces()
    {
        var clip = new Text { Contents = "  1行目\r\n2行目\n3行目  " };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("1行目 2行目 3行目"));
    }

    [Test]
    public void ResolveClipDisplayName_TextClipWithoutVisibleContents_FallsBackToClipTypeName()
    {
        var clip = new Text { Contents = " \n " };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("テキスト"));
    }

    [Test]
    public void ResolveClipDisplayName_NonTextClip_ReturnsClipTypeName()
    {
        var clip = new ShapeObject();

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("図形"));
    }
}
