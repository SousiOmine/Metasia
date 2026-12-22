using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Xml;
using Metasia.Editor.Services;
using Metasia.Editor.ViewModels.Dialogs;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Dialogs;

[TestFixture]
public class NewObjectSelectViewModelTests
{
    [Test]
    public void ClipList_ContainsTimelineReferenceObject()
    {
        var registry = new TypeRegistry();
        registry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
        var viewModel = new NewObjectSelectViewModel(new TypeCatalogService(registry), NewObjectSelectViewModel.TargetType.Clip);

        Assert.That(
            viewModel.AvailableObjectTypes.Any(x => x.Identifier == "metasia/core:TimelineReferenceObject"),
            Is.True);
    }

    [Test]
    public void ClipList_PutsBuiltInTypesBeforePluginTypes()
    {
        var registry = new TypeRegistry();
        registry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
        registry.Register("a.plugin", "EarlyPluginClip", typeof(EarlyPluginClip));
        var viewModel = new NewObjectSelectViewModel(new TypeCatalogService(registry), NewObjectSelectViewModel.TargetType.Clip);

        Assert.That(viewModel.AvailableObjectTypes.Count, Is.GreaterThan(1));
        Assert.That(viewModel.AvailableObjectTypes[0].Identifier, Does.StartWith("metasia/core:"));
        Assert.That(viewModel.AvailableObjectTypes[^1].Identifier, Is.EqualTo("a.plugin:EarlyPluginClip"));
        Assert.That(viewModel.SelectedObjectType?.Identifier, Does.StartWith("metasia/core:"));
    }

    [Test]
    public void DuplicateTargetTypes_AreListedOnce()
    {
        var registry = new TypeRegistry();
        registry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
        var viewModel = new NewObjectSelectViewModel(
            new TypeCatalogService(registry),
            NewObjectSelectViewModel.TargetType.Clip,
            NewObjectSelectViewModel.TargetType.Clip);

        Assert.That(viewModel.AvailableObjectTypes.Select(x => x.Identifier).Distinct().Count(),
            Is.EqualTo(viewModel.AvailableObjectTypes.Count));
    }

    [Metasia.Core.Attributes.ClipTypeIdentifier("EarlyPluginClip")]
    public sealed class EarlyPluginClip : Metasia.Core.Objects.Clips.ClipObject
    {
    }
}
