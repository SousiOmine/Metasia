using Metasia.Core.Coordinate.InterpolationLogic;

namespace Metasia.Core.Tests.Coordinate;

[TestFixture]
public class JavaScriptLogicTests
{
    [Test]
    public async Task Calculate_CanBeCalledConcurrently()
    {
        var logic = new JavaScriptLogic();
        const int count = 50;
        var tasks = Enumerable.Range(0, count)
            .Select(i => Task.Run(() => logic.Calculate(0, i * 2, i, 0, i * 2)))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        for (int i = 0; i < count; i++)
        {
            Assert.That(results[i], Is.EqualTo(i).Within(1e-9), $"i={i}");
        }
    }
}
