using System;

namespace Metasia.Editor.Abstractions.Logging;

/// <summary>
/// プラグインがホストのログ基盤へメッセージを出すための最小インターフェース。
/// </summary>
public interface IPluginLogger
{
    /// <summary>デバッグ情報を出力する。</summary>
    void Debug(string message);

    /// <summary>通常の情報を出力する。</summary>
    void Info(string message);

    /// <summary>警告を出力する。例外を添える場合はexceptionへ渡す。</summary>
    void Warn(string message, Exception? exception = null);

    /// <summary>エラーを出力する。例外を添える場合はexceptionへ渡す。</summary>
    void Error(string message, Exception? exception = null);
}
