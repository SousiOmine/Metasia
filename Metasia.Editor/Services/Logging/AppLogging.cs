using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.Services.Logging;

/// <summary>
/// DIで生成されないViewや静的クラスからILoggerを取得するための入り口。
/// 初期化前に呼ばれた場合はNullLoggerを返す。
/// </summary>
public static class AppLogging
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
