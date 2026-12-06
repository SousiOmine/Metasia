using System.IO;
using Metasia.Editor.Plugin.Contract;

namespace Metasia.Editor.Tests.Services.Plugins;

[TestFixture]
public class PluginContractTests
{
    [Test]
    public void 公開シグネチャが契約スナップショットと一致する()
    {
        var snapshotPath = Path.Combine(AppContext.BaseDirectory, "PluginContract.snapshot.txt");
        Assert.That(File.Exists(snapshotPath), Is.True, $"契約スナップショットが見つかりません: {snapshotPath}");

        var expected = File.ReadAllLines(snapshotPath);
        var actual = ContractSnapshotBuilder.Build();

        Assert.That(
            actual,
            Is.EqualTo(expected),
            "プラグイン契約の公開シグネチャが変わりました。PluginContract.snapshot.txtを更新し、Pluginのminorまたはmajorを上げるか判断してください。");
    }
}
