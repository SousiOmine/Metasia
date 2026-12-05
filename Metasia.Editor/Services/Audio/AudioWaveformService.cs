using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Media;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.Media;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.Services.Audio;

public sealed class AudioWaveformService : IAudioWaveformService
{
    private const int MaxCacheEntries = 64;

    private readonly MediaAccessorRouter _accessor;
    private readonly ILogger<AudioWaveformService> _logger;
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _generationSemaphore = new(1, 1);
    private long _accessCounter;

    public AudioWaveformService(MediaAccessorRouter accessor, ILogger<AudioWaveformService>? logger = null)
    {
        _accessor = accessor ?? throw new ArgumentNullException(nameof(accessor));
        _logger = logger ?? NullLogger<AudioWaveformService>.Instance;
    }

    public async Task<AudioWaveformData?> GetWaveformAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        var key = BuildCacheKey(path);
        var entry = _cache.GetOrAdd(
            key,
            _ => new CacheEntry(new Lazy<Task<AudioWaveformData?>>(
                () => GenerateAsync(path, key),
                LazyThreadSafetyMode.ExecutionAndPublication)));

        entry.LastAccess = Interlocked.Increment(ref _accessCounter);
        TrimCache();

        AudioWaveformData? data;
        try
        {
            data = await entry.Value.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }

        if (data is null)
        {
            _cache.TryRemove(key, out _);
        }

        return data;
    }

    private async Task<AudioWaveformData?> GenerateAsync(string path, string cacheKey)
    {
        await _generationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            MediaInfoResult? info = await _accessor.GetMediaInfoAsync(path).ConfigureAwait(false);
            if (info is not AudioMediaInfoResult audioInfo
                || !audioInfo.IsSuccessful
                || audioInfo.Duration <= TimeSpan.Zero)
            {
                return null;
            }

            var stopwatch = Stopwatch.StartNew();

            // 長尺ファイルは解析サンプルレートを下げ、一時メモリとデコード量を抑える。
            // 1秒あたり100ピークを維持できる範囲で4サンプル/ピークを確保する。
            int targetSampleRate = audioInfo.Duration.TotalSeconds > 1800 ? 400 : 1000;
            AudioWaveformData? data = await AudioWaveformGenerator
                .GenerateAsync(
                    _accessor,
                    path,
                    audioInfo.Duration.TotalSeconds,
                    targetSampleRate: targetSampleRate)
                .ConfigureAwait(false);

            if (data is null)
            {
                _logger.LogWarning("波形を生成できませんでした: {Path}", path);
                return null;
            }

            _logger.LogInformation(
                "波形を生成しました: {Path}, 長さ={DurationSeconds:F1}s, ピーク数={PeakCount}, 所要時間={ElapsedMs}ms, キャッシュ={CacheKey}",
                path,
                data.DurationSeconds,
                data.Peaks.Length,
                stopwatch.ElapsedMilliseconds,
                cacheKey);
            return data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "波形の生成中に例外が発生しました: {Path}", path);
            return null;
        }
        finally
        {
            _generationSemaphore.Release();
        }
    }

    private static string BuildCacheKey(string path)
    {
        var info = new FileInfo(path);
        return $"{Path.GetFullPath(path)}|{info.LastWriteTimeUtc.Ticks}|{info.Length}";
    }

    private void TrimCache()
    {
        if (_cache.Count <= MaxCacheEntries)
        {
            return;
        }

        var removeKeys = _cache
            .OrderBy(pair => pair.Value.LastAccess)
            .Take(_cache.Count - MaxCacheEntries)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in removeKeys)
        {
            _cache.TryRemove(key, out _);
        }
    }

    private sealed class CacheEntry
    {
        public CacheEntry(Lazy<Task<AudioWaveformData?>> value)
        {
            Value = value;
        }

        public Lazy<Task<AudioWaveformData?>> Value { get; }

        public long LastAccess { get; set; }
    }
}
