using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Core.Logging;

/// <summary>
/// DIで生成されないCoreのオブジェクトからロガーを取得するための入り口。
/// Editorが起動時にILoggerFactoryを設定する。初期化前はNullLoggerを返す。
/// </summary>
public static class CoreLog
{
    private static ILoggerFactory? _factory;

    public static void Initialize(ILoggerFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public static ILogger<T> For<T>()
    {
        return _factory?.CreateLogger<T>() ?? NullLogger<T>.Instance;
    }

    public static ILogger For(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _factory?.CreateLogger(type) ?? NullLogger.Instance;
    }
}
