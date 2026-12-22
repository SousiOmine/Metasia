using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Attributes;
using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Services.Properties;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class PropertyServiceTests
{
    private sealed class TestObject : IMetasiaObject
    {
        public string Id { get; set; } = "test";
        public bool IsActive { get; set; } = true;

        [EditableProperty("Name", DisplayKey = "property.test.name", FallbackText = "名前")]
        public string Name { get; set; } = "initial";

        [EditableProperty("X", DisplayKey = "property.common.x", FallbackText = "X")]
        [ValueRange(-100, 100, -50, 50)]
        public MetaNumberParam<double> X { get; set; } = CreateX();

        [EditableProperty("Visible", FallbackText = "表示")]
        public bool Visible { get; set; } = true;

        [EditableProperty("Color", FallbackText = "色")]
        public ColorRgb8 Color { get; set; } = new(1, 2, 3);

        [EditableProperty("Font", FallbackText = "フォント")]
        public MetaFontParam Font { get; set; } = new("Noto Sans", true, false);

        [EditableProperty("Target", FallbackText = "対象")]
        public LayerTarget Target { get; set; } = new(3);

        [EditableProperty("Opacity", FallbackText = "不透明度")]
        public MetaDoubleParam Opacity { get; set; } = new(0.5);

        [EditableProperty("Count", FallbackText = "回数")]
        public MetaIntParam Count { get; set; } = new(4);

        [EditableProperty("Mode", FallbackText = "モード")]
        public MetaEnumParam Mode { get; set; } = new("A", "B") { SelectedIndex = 1 };

        [EditableProperty("Blend", FallbackText = "合成")]
        public BlendModeParam Blend { get; set; } = new(BlendModeKind.Screen);

        [EditableProperty("Media", FallbackText = "メディア")]
        public MediaPath Media { get; set; } = new()
        {
            FileName = "a.png",
            Directory = "media",
            Types = new[] { MediaType.Image }
        };

        [EditableProperty("Custom", FallbackText = "独自")]
        public CustomValue Custom { get; set; } = new() { Number = 7 };

        public string NotEditable { get; set; } = "hidden";

        public sealed class CustomValue
        {
            public int Number { get; set; }
        }

        private static MetaNumberParam<double> CreateX()
        {
            var param = new MetaNumberParam<double>(10) { IsMovable = true };
            param.AddPoint(new CoordPoint { Id = "p1", Frame = 5, Value = 20, InterpolationLogic = new LinearLogic() });
            return param;
        }
    }

    [Test]
    public void GetEditableProperties_ReturnsAttributedPropertiesWithMetadata()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject();

        var properties = service.GetEditableProperties(owner);
        var byIdentifier = properties.ToDictionary(p => p.Identifier);

        Assert.That(byIdentifier.Keys, Is.EquivalentTo(new[]
        {
            "Name", "X", "Visible", "Color", "Font", "Target", "Opacity", "Count", "Mode", "Blend", "Media", "Custom"
        }));
        Assert.That(byIdentifier.ContainsKey("NotEditable"), Is.False);

        Assert.That(byIdentifier["Name"].Kind, Is.EqualTo(PropertyValueKind.String));
        Assert.That(byIdentifier["Name"].DisplayName, Is.EqualTo("名前"));
        Assert.That(byIdentifier["Name"].DisplayKey, Is.EqualTo("property.test.name"));
        Assert.That(byIdentifier["Name"].FallbackText, Is.EqualTo("名前"));
        Assert.That(byIdentifier["Name"].Value, Is.EqualTo("initial"));
        Assert.That(byIdentifier["Name"].Min, Is.Null);
        Assert.That(byIdentifier["Name"].Max, Is.Null);
        Assert.That(byIdentifier["Name"].RecommendedMin, Is.Null);
        Assert.That(byIdentifier["Name"].RecommendedMax, Is.Null);

        Assert.That(byIdentifier["X"].Kind, Is.EqualTo(PropertyValueKind.NumberParam));
        Assert.That(byIdentifier["X"].Min, Is.EqualTo(-100));
        Assert.That(byIdentifier["X"].Max, Is.EqualTo(100));
        Assert.That(byIdentifier["X"].RecommendedMin, Is.EqualTo(-50));
        Assert.That(byIdentifier["X"].RecommendedMax, Is.EqualTo(50));

        Assert.That(byIdentifier["Visible"].Kind, Is.EqualTo(PropertyValueKind.Bool));
        Assert.That(byIdentifier["Color"].Kind, Is.EqualTo(PropertyValueKind.Color));
        Assert.That(byIdentifier["Font"].Kind, Is.EqualTo(PropertyValueKind.Font));
        Assert.That(byIdentifier["Target"].Kind, Is.EqualTo(PropertyValueKind.LayerTarget));
        Assert.That(byIdentifier["Opacity"].Kind, Is.EqualTo(PropertyValueKind.DoubleParam));
        Assert.That(byIdentifier["Count"].Kind, Is.EqualTo(PropertyValueKind.IntParam));
        Assert.That(byIdentifier["Mode"].Kind, Is.EqualTo(PropertyValueKind.EnumParam));
        Assert.That(byIdentifier["Blend"].Kind, Is.EqualTo(PropertyValueKind.BlendMode));
        Assert.That(byIdentifier["Media"].Kind, Is.EqualTo(PropertyValueKind.MediaPath));
        Assert.That(byIdentifier["Custom"].Kind, Is.EqualTo(PropertyValueKind.Other));
        Assert.That(byIdentifier["Custom"].Value, Is.SameAs(owner.Custom));
        Assert.That(byIdentifier["Opacity"].Min, Is.Null);
        Assert.That(byIdentifier["Opacity"].Max, Is.Null);
        Assert.That(byIdentifier["Opacity"].RecommendedMin, Is.Null);
        Assert.That(byIdentifier["Opacity"].RecommendedMax, Is.Null);
        Assert.That(byIdentifier["Count"].Min, Is.Null);
    }

    [Test]
    public void FindEditableProperty_ReturnsMatchingPropertyOrNull()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject();

        EditablePropertySnapshot? found = service.FindEditableProperty(owner, "X");

        Assert.That(found, Is.Not.Null);
        Assert.That(found!.Identifier, Is.EqualTo("X"));
        Assert.That(found.Kind, Is.EqualTo(PropertyValueKind.NumberParam));
        Assert.That(service.FindEditableProperty(owner, "Missing"), Is.Null);

        Assert.Throws<ArgumentNullException>(() => service.GetEditableProperties(null!));
        Assert.Throws<ArgumentNullException>(() => service.FindEditableProperty(null!, "X"));
        Assert.Throws<ArgumentException>(() => service.FindEditableProperty(owner, " "));
    }

    [Test]
    public void ValuesAreSnapshots_ChangingReturnedValuesDoesNotAffectOwner()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject();
        var properties = service.GetEditableProperties(owner).ToDictionary(p => p.Identifier);

        ((ColorRgb8)properties["Color"].Value!).R = 99;
        Assert.That(owner.Color.R, Is.EqualTo(1));

        ((MetaFontParam)properties["Font"].Value!).FamilyName = "Changed";
        Assert.That(owner.Font.FamilyName, Is.EqualTo("Noto Sans"));

        Assert.That(properties["Target"].Value, Is.Not.SameAs(owner.Target));

        ((MetaDoubleParam)properties["Opacity"].Value!).Value = 0.9;
        Assert.That(owner.Opacity.Value, Is.EqualTo(0.5));

        ((MetaIntParam)properties["Count"].Value!).Value = 9;
        Assert.That(owner.Count.Value, Is.EqualTo(4));

        ((MetaEnumParam)properties["Mode"].Value!).SelectedIndex = 0;
        Assert.That(owner.Mode.SelectedIndex, Is.EqualTo(1));

        ((BlendModeParam)properties["Blend"].Value!).Value = BlendModeKind.Multiply;
        Assert.That(owner.Blend.Value, Is.EqualTo(BlendModeKind.Screen));

        var media = (MediaPath)properties["Media"].Value!;
        media.FileName = "changed.png";
        media.Types[0] = MediaType.Audio;
        Assert.That(owner.Media.FileName, Is.EqualTo("a.png"));
        Assert.That(owner.Media.Types[0], Is.EqualTo(MediaType.Image));
        Assert.That(media.Types, Is.Not.SameAs(owner.Media.Types));

        var number = (MetaNumberParam<double>)properties["X"].Value!;
        number.StartPoint.Value = 999;
        number.Params[0].Value = 888;
        Assert.That(owner.X.StartPoint.Value, Is.EqualTo(10));
        Assert.That(owner.X.Params[0].Value, Is.EqualTo(20));
        Assert.That(number.StartPoint, Is.Not.SameAs(owner.X.StartPoint));
        Assert.That(number.Params[0], Is.Not.SameAs(owner.X.Params[0]));
        Assert.That(number.Params[0].InterpolationLogic, Is.Not.SameAs(owner.X.Params[0].InterpolationLogic));
        Assert.That(number.IsMovable, Is.True);
    }

    [Test]
    public void Snapshot_PreservesEnumSelectedIndexOutsideOptions()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject();
        owner.Mode.SelectedIndex = 5;

        var mode = (MetaEnumParam)service.FindEditableProperty(owner, "Mode")!.Value!;

        Assert.That(mode.SelectedIndex, Is.EqualTo(5));
    }

    [Test]
    public void Snapshot_MediaPathWithNullTypesReturnsEmptyTypes()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject
        {
            Media = new MediaPath { FileName = "x", Directory = "d", Types = null! }
        };

        var media = (MediaPath)service.FindEditableProperty(owner, "Media")!.Value!;

        Assert.That(media.Types, Is.Empty);
    }

    [Test]
    public void OwnerChangesAfterRead_DoNotChangeReturnedValues()
    {
        var service = new PropertyService(() => true);
        var owner = new TestObject();
        var x = (MetaNumberParam<double>)service.FindEditableProperty(owner, "X")!.Value!;
        var color = (ColorRgb8)service.FindEditableProperty(owner, "Color")!.Value!;

        owner.X = new MetaNumberParam<double>(500);
        owner.Color.R = 200;

        Assert.That(x.StartPoint.Value, Is.EqualTo(10));
        Assert.That(color.R, Is.EqualTo(1));
    }

    [Test]
    public void NonUiThreadCall_ThrowsInvalidOperationException()
    {
        var service = new PropertyService(() => false);
        var owner = new TestObject();

        Assert.Throws<InvalidOperationException>(() => service.GetEditableProperties(owner));
        Assert.Throws<InvalidOperationException>(() => service.FindEditableProperty(owner, "X"));
    }

    [Test]
    public void ReadsBuiltInClipAndEffectProperties()
    {
        var service = new PropertyService(() => true);
        var clip = new Text { Contents = "hello" };

        var clipProperties = service.GetEditableProperties(clip);
        var font = clipProperties.Single(p => p.Identifier == "Font");
        Assert.That(font.Kind, Is.EqualTo(PropertyValueKind.Font));
        Assert.That(font.Value, Is.InstanceOf<MetaFontParam>());

        var visualEffect = new BorderEffect();
        var effectProperties = service.GetEditableProperties(visualEffect);
        var borderSize = effectProperties.Single(p => p.Identifier == "BorderSize");
        Assert.That(borderSize.Kind, Is.EqualTo(PropertyValueKind.NumberParam));
        Assert.That(borderSize.Min, Is.EqualTo(0));
        Assert.That(borderSize.Max, Is.EqualTo(500));

        var audioEffect = new VolumeFadeEffect();
        var audioEffectProperties = service.GetEditableProperties(audioEffect);
        Assert.That(audioEffectProperties.Select(p => p.Identifier), Does.Contain("FadeInTimeFromSeconds"));
    }
}
