using System;
using System.IO;
using System.Linq;
using Metasia.Editor.Services.Logging;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services.Logging;

[TestFixture]
public class FileLogWriterTests
{
    private string _directory = string.Empty;

    [SetUp]
    public void Setup()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FileLogWriterTests", Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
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
    public void Write_CreatesDirectoryAndFormatsLine()
    {
        using var writer = new FileLogWriter(_directory);
        var timestamp = DateTimeOffset.Now;

        writer.Write(timestamp, "INFO", "Startup", "起動しました。");

        Assert.That(Directory.Exists(_directory), Is.True);
        Assert.That(writer.CurrentFilePath, Is.Not.Null);

        var text = ReadAllTextShared(writer.CurrentFilePath!);
        var expectedTimestamp = timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff");
        Assert.That(text, Does.Contain($"{expectedTimestamp} [INFO ] [Startup] 起動しました。"));
    }

    [Test]
    public void Write_WritesExceptionDetails()
    {
        using var writer = new FileLogWriter(_directory);

        writer.Write(DateTimeOffset.Now, "ERROR", "Encode", "失敗しました。", new InvalidOperationException("boom"));

        var text = ReadAllTextShared(writer.CurrentFilePath!);
        Assert.That(text, Does.Contain("[ERROR] [Encode] 失敗しました。"));
        Assert.That(text, Does.Contain("System.InvalidOperationException: boom"));
    }

    [Test]
    public void Write_RollsFileWhenSizeLimitIsExceeded()
    {
        using var writer = new FileLogWriter(_directory, maxFileSizeBytes: 256, maxFileCount: 3);

        for (var index = 0; index < 50; index++)
        {
            writer.Write(DateTimeOffset.Now, "INFO", "Test", new string('a', 100));
        }

        var files = Directory.GetFiles(_directory, "metasia-*.log");
        Assert.That(files.Length, Is.LessThanOrEqualTo(3));
        Assert.That(files.Length, Is.GreaterThan(1));
    }

    [Test]
    public void Write_UsesDailyFileName()
    {
        using var writer = new FileLogWriter(_directory);

        writer.Write(DateTimeOffset.Now, "INFO", "Test", "message");

        var fileName = Path.GetFileName(writer.CurrentFilePath!);
        Assert.That(fileName, Does.Match(@"^metasia-\d{8}\.log$"));
    }
}
