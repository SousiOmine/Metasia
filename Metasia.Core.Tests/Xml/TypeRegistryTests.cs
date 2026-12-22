using System.Linq;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Xml;
using NUnit.Framework;

namespace Metasia.Core.Tests.Xml;

[TestFixture]
public class TypeRegistryTests
{
    private TypeRegistry _registry = null!;

    [SetUp]
    public void SetUp()
    {
        _registry = new TypeRegistry();
        _registry.RegisterAssemblyTypes("metasia/core", typeof(ClipObject).Assembly);
        _registry.RegisterAssemblyTypes("metasia/core", typeof(IInterpolationLogic).Assembly);
    }

    [Test]
    public void RegisterAssemblyTypes_UsesAttributeIdentifierForBuiltInTypes()
    {
        Assert.That(_registry.GetTypeId(typeof(ShapeObject)), Is.EqualTo("metasia/core:Shape"));
        Assert.That(_registry.GetTypeId(typeof(kariHelloObject)), Is.EqualTo("metasia/core:HelloObject"));
        Assert.That(_registry.GetType("metasia/core:Shape"), Is.EqualTo(typeof(ShapeObject)));
    }

    [Test]
    public void GetType_ResolvesLegacyClassNameTypeId()
    {
        Assert.That(_registry.GetType("metasia/core:ShapeObject"), Is.EqualTo(typeof(ShapeObject)));
        Assert.That(_registry.GetType("metasia/core:kariHelloObject"), Is.EqualTo(typeof(kariHelloObject)));
    }

    [Test]
    public void GetTypeIdByTypeName_ReturnsCanonicalTypeId()
    {
        Assert.That(_registry.GetTypeIdByTypeName(nameof(ShapeObject)), Is.EqualTo("metasia/core:Shape"));
        Assert.That(_registry.GetTypeByTypeName(nameof(ShapeObject)), Is.EqualTo(typeof(ShapeObject)));
    }

    [Test]
    public void GetAllRegisteredTypes_DoesNotContainDuplicateTypes()
    {
        var types = _registry.GetAllRegisteredTypes();
        Assert.That(types.Distinct().Count(), Is.EqualTo(types.Length));
    }
}
