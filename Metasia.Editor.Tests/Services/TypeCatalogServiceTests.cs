using System;
using System.Linq;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.Services;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class TypeCatalogServiceTests
{
    private TypeRegistry _registry = null!;
    private TypeCatalogService _catalog = null!;

    [SetUp]
    public void SetUp()
    {
        _registry = new TypeRegistry();
        _registry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
        _registry.RegisterAssemblyTypes("metasia/core", typeof(Metasia.Core.Coordinate.InterpolationLogic.IInterpolationLogic).Assembly);
        _catalog = new TypeCatalogService(_registry);
    }

    [Test]
    public void GetTypes_ReturnsBuiltInTypesWithAttributeIdentifiers()
    {
        var clipTypes = _catalog.GetTypes(TypeKind.Clip);

        Assert.That(clipTypes.Any(x => x.TypeId == "metasia/core:Text"), Is.True);
        Assert.That(clipTypes.Any(x => x.TypeId == "metasia/core:Shape"), Is.True);
        Assert.That(clipTypes.Any(x => x.TypeId == "metasia/core:ShapeObject"), Is.False);
        Assert.That(clipTypes.Any(x => x.TypeId == "metasia/core:UnknownClipObject"), Is.False);
        Assert.That(clipTypes.All(x => x.Kind == TypeKind.Clip), Is.True);
        Assert.That(clipTypes.All(x => x.PluginIdentifier is null), Is.True);
        Assert.That(clipTypes.Select(x => x.TypeId), Is.Ordered);
    }

    [Test]
    public void GetTypes_All_ContainsClipAndEffectTypes()
    {
        var all = _catalog.GetTypes();

        Assert.That(all.Any(x => x.TypeId == "metasia/core:FlipEffect" && x.Kind == TypeKind.VisualEffect), Is.True);
        Assert.That(all.Any(x => x.TypeId == "metasia/core:VolumeFadeEffect" && x.Kind == TypeKind.AudioEffect), Is.True);
        Assert.That(all.All(x => x.Kind == TypeKind.Clip || x.Kind == TypeKind.VisualEffect || x.Kind == TypeKind.AudioEffect), Is.True);
    }

    [Test]
    public void Find_ReturnsEntryWithDisplayName()
    {
        var entry = _catalog.Find("metasia/core:Text");

        Assert.That(entry, Is.Not.Null);
        Assert.That(entry!.Kind, Is.EqualTo(TypeKind.Clip));
        Assert.That(entry.DisplayName, Is.EqualTo("テキスト"));
        Assert.That(_catalog.Find("missing:id"), Is.Null);
    }

    [Test]
    public void CreateClip_CreatesInstanceWithNewId()
    {
        var clip = _catalog.CreateClip("metasia/core:Text");
        var shape = _catalog.CreateClip("metasia/core:Shape");

        Assert.That(clip, Is.InstanceOf<Text>());
        Assert.That(clip.Id, Is.Not.Empty);
        Assert.That(shape, Is.InstanceOf<ShapeObject>());
    }

    [Test]
    public void CreateEffects_CreateMatchingEffectTypes()
    {
        Assert.That(_catalog.CreateVisualEffect("metasia/core:FlipEffect"), Is.InstanceOf<FlipEffect>());
        Assert.That(_catalog.CreateAudioEffect("metasia/core:VolumeFadeEffect"), Is.InstanceOf<VolumeFadeEffect>());
    }

    [Test]
    public void CreateMethods_WithWrongKindOrUnknownId_Throw()
    {
        Assert.Throws<ArgumentException>(() => _catalog.CreateClip("metasia/core:FlipEffect"));
        Assert.Throws<ArgumentException>(() => _catalog.CreateVisualEffect("metasia/core:Text"));
        Assert.Throws<ArgumentException>(() => _catalog.CreateAudioEffect("missing:id"));
    }

    [Test]
    public void CreateAndFind_DoNotAcceptLegacyClassNameTypeId()
    {
        Assert.That(_catalog.Find("metasia/core:ShapeObject"), Is.Null);
        Assert.Throws<ArgumentException>(() => _catalog.CreateClip("metasia/core:ShapeObject"));
    }

    [Test]
    public void GetTypes_IncludesPluginTypesWithPluginIdentifier()
    {
        _registry.Register("sample.plugin", "SampleClip", typeof(PluginClip));

        var entry = _catalog.Find("sample.plugin:SampleClip");

        Assert.That(entry, Is.Not.Null);
        Assert.That(entry!.Kind, Is.EqualTo(TypeKind.Clip));
        Assert.That(entry.PluginIdentifier, Is.EqualTo("sample.plugin"));
        Assert.That(_catalog.CreateClip("sample.plugin:SampleClip"), Is.InstanceOf<PluginClip>());
    }

    [ClipTypeIdentifier("SampleClip", FallbackText = "サンプル")]
    public sealed class PluginClip : ClipObject
    {
    }
}
