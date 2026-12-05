using System;

namespace Metasia.Editor.Abstractions.Logging;

/// <summary>
/// プラグインがホストのログ基盤へメッセージを出すための最小インターフェース。
/// </summary>
public interface IPluginLogger
{
    void Debug(string message);

    void Info(string message);

    void Warn(string message, Exception? exception = null);

    void Error(string message, Exception? exception = null);
}
