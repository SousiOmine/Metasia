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
    public void ResolveClipDisplayName_CustomClipOverride_UsesReturnedText()
    {
        var clip = new CustomDisplayClip { DisplayText = "  独自の表示  " };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("独自の表示"));
    }

    [Test]
    public void ResolveClipDisplayName_CustomClipOverrideWithLineBreaks_JoinsLinesWithSpaces()
    {
        var clip = new CustomDisplayClip { DisplayText = "1行目\n2行目" };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("1行目 2行目"));
    }

    [Test]
    public void ResolveClipDisplayName_CustomClipWithoutDisplayText_ReturnsClipTypeName()
    {
        var clip = new CustomDisplayClip();

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("Custom Display Clip"));
    }

    [Test]
    public void ResolveClipDisplayName_CustomClipWithWhitespace_ReturnsClipTypeName()
    {
        var clip = new CustomDisplayClip { DisplayText = " \r\n " };

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("Custom Display Clip"));
    }

    [Test]
    public void ResolveClipDisplayName_CustomClipThrows_ReturnsClipTypeName()
    {
        var clip = new ThrowingClip();

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("Throwing Clip"));
    }

    [Test]
    public void ResolveClipDisplayName_NonTextClip_ReturnsClipTypeName()
    {
        var clip = new ShapeObject();

        Assert.That(DisplayTextResolver.ResolveClipDisplayName(clip), Is.EqualTo("図形"));
    }

    private sealed class CustomDisplayClip : ClipObject
    {
        public string? DisplayText { get; set; }

        public override string? GetTimelineDisplayText() => DisplayText;
    }

    private sealed class ThrowingClip : ClipObject
    {
        public override string? GetTimelineDisplayText()
        {
            throw new InvalidOperationException("表示名の取得に失敗しました。");
        }
    }
}
