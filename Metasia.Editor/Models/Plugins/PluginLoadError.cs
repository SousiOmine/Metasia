using System;

namespace Metasia.Editor.Models.Plugins;

/// <summary>
/// プラグインの読み込みや初期化に失敗したときの情報。
/// </summary>
public sealed record PluginLoadError(string Source, string Message, Exception? Exception);
