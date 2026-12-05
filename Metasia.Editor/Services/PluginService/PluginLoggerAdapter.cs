using System;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Abstractions.Logging;

namespace Metasia.Editor.Services.PluginService;

internal sealed class PluginLoggerAdapter : IPluginLogger
{
    private readonly ILogger _logger;

    public PluginLoggerAdapter(ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void Debug(string message)
    {
        _logger.LogDebug("{Message}", message);
    }

    public void Info(string message)
    {
        _logger.LogInformation("{Message}", message);
    }

    public void Warn(string message, Exception? exception = null)
    {
        _logger.LogWarning(exception, "{Message}", message);
    }

    public void Error(string message, Exception? exception = null)
    {
        _logger.LogError(exception, "{Message}", message);
    }
}
