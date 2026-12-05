using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Metasia.Editor.Services.Logging;

/// <summary>
/// アプリケーションログをファイルへ書き出す。
/// 日付ごとにファイルを分け、指定サイズを超えたら連番のファイルへ切り替える。
/// </summary>
public sealed class FileLogWriter : IDisposable
{
    public const long DefaultMaxFileSizeBytes = 10 * 1024 * 1024;
    public const int DefaultMaxFileCount = 5;

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _directoryPath;
    private readonly long _maxFileSizeBytes;
    private readonly int _maxFileCount;
    private readonly object _sync = new();

    private StreamWriter? _writer;
    private DateOnly _currentDate;
    private string? _currentFilePath;
    private bool _disposed;

    public FileLogWriter(
        string directoryPath,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes,
        int maxFileCount = DefaultMaxFileCount)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException("ログの保存先が指定されていません。", nameof(directoryPath));
        }
        if (maxFileSizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes));
        }
        if (maxFileCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFileCount));
        }

        _directoryPath = directoryPath;
        _maxFileSizeBytes = maxFileSizeBytes;
        _maxFileCount = maxFileCount;

        Directory.CreateDirectory(_directoryPath);
        DeleteOldFiles();
    }

    public string DirectoryPath => _directoryPath;

    public string? CurrentFilePath
    {
        get
        {
            lock (_sync)
            {
                return _currentFilePath;
            }
        }
    }

    public void Write(DateTimeOffset timestamp, string level, string category, string message, Exception? exception = null)
    {
        var localTimestamp = timestamp.ToLocalTime();

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                EnsureWriter(DateOnly.FromDateTime(localTimestamp.DateTime));
                if (_writer is null)
                {
                    return;
                }

                _writer.Write(localTimestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                _writer.Write(" [");
                _writer.Write(level.PadRight(5));
                _writer.Write("] [");
                _writer.Write(category);
                _writer.Write("] ");
                _writer.WriteLine(message);

                if (exception is not null)
                {
                    _writer.WriteLine(exception);
                }

                _writer.Flush();

                if (_writer.BaseStream.Length >= _maxFileSizeBytes)
                {
                    CloseWriter();
                    DeleteOldFiles();
                }
            }
            catch (Exception writeException)
            {
                CloseWriter();
                Debug.WriteLine($"ログの書き込みに失敗しました: {writeException.Message}");
            }
        }
    }

    private void EnsureWriter(DateOnly date)
    {
        if (_writer is not null && _currentDate == date)
        {
            return;
        }

        CloseWriter();
        _currentDate = date;

        if (!TryOpenWritableFile(date, out var path, out var stream))
        {
            _currentFilePath = null;
            return;
        }

        _currentFilePath = path;
        _writer = new StreamWriter(stream!, Utf8NoBom);
        DeleteOldFiles();
    }

    private bool TryOpenWritableFile(DateOnly date, out string? path, out FileStream? stream)
    {
        path = null;
        stream = null;

        for (var index = 0; index < 1000; index++)
        {
            var fileName = index == 0
                ? $"metasia-{date:yyyyMMdd}.log"
                : $"metasia-{date:yyyyMMdd}-{index}.log";
            var candidate = Path.Combine(_directoryPath, fileName);

            if (File.Exists(candidate))
            {
                try
                {
                    if (new FileInfo(candidate).Length >= _maxFileSizeBytes)
                    {
                        continue;
                    }
                }
                catch (IOException)
                {
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }
            }

            try
            {
                stream = new FileStream(candidate, FileMode.Append, FileAccess.Write, FileShare.Read);
                path = candidate;
                return true;
            }
            catch (IOException)
            {
                // 開けないファイルは次の連番へ進む
            }
            catch (UnauthorizedAccessException)
            {
                // 開けないファイルは次の連番へ進む
            }
        }

        return false;
    }

    private void DeleteOldFiles()
    {
        try
        {
            var files = Directory
                .GetFiles(_directoryPath, "metasia-*.log")
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .ToList();

            foreach (var file in files.Skip(_maxFileCount))
            {
                if (string.Equals(file.FullName, _currentFilePath, StringComparison.Ordinal))
                {
                    continue;
                }

                try
                {
                    file.Delete();
                }
                catch (IOException)
                {
                    // 使用中のファイルは次回の削除に任せる
                }
                catch (UnauthorizedAccessException)
                {
                    // 削除できないファイルは次回の削除に任せる
                }
            }
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void CloseWriter()
    {
        if (_writer is null)
        {
            return;
        }

        try
        {
            _writer.Flush();
        }
        catch (IOException)
        {
        }

        _writer.Dispose();
        _writer = null;
        _currentFilePath = null;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CloseWriter();
        }
    }
}
