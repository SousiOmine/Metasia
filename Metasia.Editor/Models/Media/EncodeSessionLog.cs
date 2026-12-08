using System;
using System.Collections.Generic;
using Metasia.Core.Encode;

namespace Metasia.Editor.Models.Media;

/// <summary>
/// エンコードキューの1件分のメタデータ。プラグイン契約には含めない。
/// </summary>
public sealed record EncodeJobMetadata(
    string EncoderName,
    string PluginIdentifier,
    string TimelineId,
    DateTimeOffset QueuedAt);

/// <summary>
/// 実行中・待機中のエンコーダーと終了済みの履歴を同じ時点で取得したもの。
/// </summary>
public sealed record EncodeQueueSnapshot(
    IReadOnlyList<IEditorEncoder> Encoders,
    IReadOnlyList<EncodeSessionLogEntry> SessionLog);

/// <summary>
/// 終了したエンコードの記録。エンコーダーとセッションを破棄した後も残す。
/// </summary>
public sealed record EncodeSessionLogEntry(
    string EncoderName,
    string PluginIdentifier,
    string TimelineId,
    string OutputPath,
    DateTimeOffset QueuedAt,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    IEncoder.EncoderState Result,
    string? ErrorMessage)
{
    public TimeSpan Duration => FinishedAt - StartedAt;
}
