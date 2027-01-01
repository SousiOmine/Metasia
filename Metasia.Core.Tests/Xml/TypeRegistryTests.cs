using System.Linq;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Xml;
using NUnit.Framework;
using FirstClip = Metasia.Core.Tests.Xml.First.Clip;
using SecondClip = Metasia.Core.Tests.Xml.Second.Clip;

namespace Metasia.Core.Tests.Xml
{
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
        public void GetTypeIdByFullName_ReturnsCanonicalTypeId()
        {
            Assert.That(_registry.GetTypeIdByFullName(typeof(ShapeObject).FullName!), Is.EqualTo("metasia/core:Shape"));
            Assert.That(_registry.GetTypeByFullName(typeof(ShapeObject).FullName!), Is.EqualTo(typeof(ShapeObject)));
        }

        [Test]
        public void GetTypeIdByFullName_DistinguishesTypesWithSameClassName()
        {
            _registry.Register("plugin.a", "Clip", typeof(FirstClip));
            _registry.Register("plugin.b", "Clip", typeof(SecondClip));

            Assert.That(_registry.GetTypeIdByFullName(typeof(FirstClip).FullName!), Is.EqualTo("plugin.a:Clip"));
            Assert.That(_registry.GetTypeIdByFullName(typeof(SecondClip).FullName!), Is.EqualTo("plugin.b:Clip"));
            Assert.That(_registry.GetTypeByFullName(typeof(FirstClip).FullName!), Is.EqualTo(typeof(FirstClip)));
        }

        [Test]
        public void GetXmlTypeName_UsesClassNameWhenUnique()
        {
            Assert.That(_registry.GetXmlTypeName(typeof(ShapeObject)), Is.EqualTo("ShapeObject"));
            Assert.That(_registry.GetTypeByXmlTypeName("ShapeObject"), Is.EqualTo(typeof(ShapeObject)));
        }

        [Test]
        public void Register_SameClassNameInDifferentNamespaces_CoexistWithDistinctXmlTypeNames()
        {
            _registry.Register("plugin.a", "Clip", typeof(FirstClip));
            _registry.Register("plugin.b", "Clip", typeof(SecondClip));

            Assert.That(_registry.GetType("plugin.a:Clip"), Is.EqualTo(typeof(FirstClip)));
            Assert.That(_registry.GetType("plugin.b:Clip"), Is.EqualTo(typeof(SecondClip)));

            var firstName = _registry.GetXmlTypeName(typeof(FirstClip));
            var secondName = _registry.GetXmlTypeName(typeof(SecondClip));
            Assert.That(firstName, Is.EqualTo("Clip"));
            Assert.That(secondName, Is.Not.Null);
            Assert.That(secondName, Is.Not.EqualTo(firstName));
            Assert.That(_registry.GetTypeByXmlTypeName(firstName!), Is.EqualTo(typeof(FirstClip)));
            Assert.That(_registry.GetTypeByXmlTypeName(secondName!), Is.EqualTo(typeof(SecondClip)));
        }

        [Test]
        public void Register_ReplacingType_ReleasesPreviousXmlTypeName()
        {
            var registry = new TypeRegistry();
            registry.Register("plugin.a", "Clip", typeof(FirstClip));
            registry.Register("plugin.a", "Clip", typeof(SecondClip));

            Assert.That(registry.GetType("plugin.a:Clip"), Is.EqualTo(typeof(SecondClip)));
            Assert.That(registry.GetTypeId(typeof(FirstClip)), Is.Null);
            Assert.That(registry.GetAllRegisteredTypes(), Is.EquivalentTo(new[] { typeof(SecondClip) }));
        }

        [Test]
        public void UnregisterPlugin_RemovesXmlTypeNameLookup()
        {
            _registry.Register("plugin.a", "FirstClip", typeof(FirstClip));
            _registry.Register("plugin.b", "SecondClip", typeof(SecondClip));
            var firstName = _registry.GetXmlTypeName(typeof(FirstClip))!;

            _registry.UnregisterPlugin("plugin.a");

            Assert.That(_registry.GetType("plugin.a:FirstClip"), Is.Null);
            Assert.That(_registry.GetTypeByXmlTypeName(firstName), Is.Null);
            Assert.That(_registry.GetType("plugin.b:SecondClip"), Is.EqualTo(typeof(SecondClip)));
        }

        [Test]
        public void Register_TypeMovedToAnotherTypeId_ReleasesBothPreviousEntries()
        {
            var registry = new TypeRegistry();
            registry.Register("plugin.a", "First", typeof(FirstClip));
            registry.Register("plugin.a", "Second", typeof(SecondClip));

            registry.Register("plugin.a", "Second", typeof(FirstClip));

            Assert.That(registry.GetType("plugin.a:Second"), Is.EqualTo(typeof(FirstClip)));
            Assert.That(registry.GetTypeId(typeof(FirstClip)), Is.EqualTo("plugin.a:Second"));
            Assert.That(registry.GetTypeId(typeof(SecondClip)), Is.Null);
            Assert.That(registry.GetAllRegisteredTypes(), Is.EquivalentTo(new[] { typeof(FirstClip) }));
            Assert.That(registry.GetXmlTypeName(typeof(SecondClip)), Is.Null);
            Assert.That(registry.GetTypeByXmlTypeName(nameof(SecondClip)), Is.Null);
        }

        [Test]
        public void GetAllRegisteredTypes_DoesNotContainDuplicateTypes()
        {
            var types = _registry.GetAllRegisteredTypes();
            Assert.That(types.Distinct().Count(), Is.EqualTo(types.Length));
        }

        [Test]
        public async Task ConcurrentRegisterAndRead_DoesNotThrow()
        {
            var registry = new TypeRegistry();
            var types = new[]
            {
            typeof(ShapeObject),
            typeof(kariHelloObject),
            typeof(ClipObject)
        };
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var writer = Task.Run(async () =>
            {
                await startGate.Task;
                for (var i = 0; i < 1000; i++)
                {
                    var type = types[i % types.Length];
                    registry.Register("plugin.concurrent", "Type" + i, type);
                    registry.GetAllRegisteredTypes();
                    registry.UnregisterPlugin("plugin.concurrent");
                    registry.GetXmlTypeName(type);
                }
            });
            var readers = Enumerable.Range(0, 4).Select(readerIndex => Task.Run(async () =>
            {
                await startGate.Task;
                for (var i = 0; i < 1000; i++)
                {
                    registry.GetAllRegisteredTypes();
                    registry.GetType("plugin.concurrent:Type1");
                    registry.GetTypeIdByFullName(typeof(ShapeObject).FullName!);
                    registry.GetTypeByXmlTypeName("ShapeObject");
                }
            })).ToArray();

            startGate.SetResult();
            await Task.WhenAll(readers.Append(writer));
        }
    }

}

namespace Metasia.Core.Tests.Xml.First
{
    public class Clip
    {
    }
}

namespace Metasia.Core.Tests.Xml.Second
{
    public class Clip
    {
    }
}
