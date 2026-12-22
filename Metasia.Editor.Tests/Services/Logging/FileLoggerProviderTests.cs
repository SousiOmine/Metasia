using System;
using System.IO;
using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services.Logging;

[TestFixture]
public class FileLoggerProviderTests
{
    private string _directory = string.Empty;
    private FileLogWriter _writer = null!;
    private FileLoggerProvider _provider = null!;

    [SetUp]
    public void Setup()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FileLoggerProviderTests", Guid.NewGuid().ToString("N"));
        _writer = new FileLogWriter(_directory);
        _provider = new FileLoggerProvider(_writer, ownsWriter: true);
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        _writer.Dispose();

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static string ReadAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Test]
    public void Log_WritesCategoryLevelAndMessage()
    {
        var logger = _provider.CreateLogger("Test.Category");

        logger.LogInformation("処理を開始しました。");

        var text = ReadAllTextShared(_writer.CurrentFilePath!);
        Assert.That(text, Does.Contain("[INFO ] [Test.Category] 処理を開始しました。"));
    }

    [Test]
    public void Log_WritesExceptionDetails()
    {
        var logger = _provider.CreateLogger("Test.Category");

        logger.LogError(new InvalidOperationException("boom"), "処理に失敗しました。");

        var text = ReadAllTextShared(_writer.CurrentFilePath!);
        Assert.That(text, Does.Contain("[ERROR] [Test.Category] 処理に失敗しました。"));
        Assert.That(text, Does.Contain("System.InvalidOperationException: boom"));
    }

    [TestCase(LogLevel.Trace, "TRACE")]
    [TestCase(LogLevel.Debug, "DEBUG")]
    [TestCase(LogLevel.Information, "INFO")]
    [TestCase(LogLevel.Warning, "WARN")]
    [TestCase(LogLevel.Error, "ERROR")]
    [TestCase(LogLevel.Critical, "FATAL")]
    public void Log_MapsLogLevelToLogFileLevel(LogLevel logLevel, string expected)
    {
        var logger = _provider.CreateLogger("Level");

        logger.Log(logLevel, "message");

        var text = ReadAllTextShared(_writer.CurrentFilePath!);
        Assert.That(text, Does.Contain($"[{expected.PadRight(5)}] [Level] message"));
    }

    [Test]
    public void Log_FormatsStructuredValues()
    {
        var logger = _provider.CreateLogger("Structured");

        logger.LogInformation("ファイルを開きました。 Path={Path}, Size={Size}", "/tmp/a.txt", 42);

        var text = ReadAllTextShared(_writer.CurrentFilePath!);
        Assert.That(text, Does.Contain("ファイルを開きました。 Path=/tmp/a.txt, Size=42"));
    }
}
