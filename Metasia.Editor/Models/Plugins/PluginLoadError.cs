using System;

namespace Metasia.Editor.Models.Plugins;

/// <summary>
/// プラグインの読み込みや初期化に失敗したとき、または警告が出たときの情報。
/// Sourceはプラグイン識別子、DLLのパス、または読み込み処理の種類を表す。
/// </summary>
public sealed record PluginLoadError(string Source, string Message, Exception? Exception)
{
    /// <summary>
    /// 警告や失敗の対象がプラグインのDLLに関係する場合、そのDLLのパス。
    /// </summary>
    public string? AssemblyPath { get; init; }

    /// <summary>
    /// 対象のプラグイン識別子が分かる場合の識別子。
    /// </summary>
    public string? PluginIdentifier { get; init; }
}
