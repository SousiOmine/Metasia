using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using Metasia.Core.Encode;
using Metasia.Editor.Models.Media;

namespace Metasia.Editor.Services;

/// <summary>
/// エディタ内でエンコーダを管理したりする
/// </summary>
public interface IEncodeService
{
    /// <summary>
    /// 実行中と待機中のエンコーダー。終了したものは含まない。
    /// </summary>
    IReadOnlyList<IEditorEncoder> Encoders { get; }

    /// <summary>
    /// 終了したエンコードの履歴。新しいものほど後ろに並ぶ。
    /// </summary>
    IReadOnlyList<EncodeSessionLogEntry> SessionLog { get; }

    /// <summary>
    /// 同時に実行するエンコードの上限。
    /// </summary>
    int ConcurrentEncodeCount { get; }

    /// <summary>
    /// 実行中・待機中と履歴を同じロックで取得する。表示の組み立て中に状態が変わっても重複しない。
    /// </summary>
    EncodeQueueSnapshot GetSnapshot();

    /// <summary>
    /// キューに追加されたり削除されたりしたときに発行されるイベント
    /// </summary>
    event EventHandler<EventArgs> QueueUpdated;

    void QueueEncode(IEditorEncoder encoder, EncodeJobMetadata? metadata = null);
    void Cancel(IEditorEncoder encoder);
    void Delete(IEditorEncoder encoder);
    void ClearQueue();
}
