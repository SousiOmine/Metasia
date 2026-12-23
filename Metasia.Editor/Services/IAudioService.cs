using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Sounds;

namespace Metasia.Editor.Services;

/// <summary>
/// 音声をデバイスのスピーカーから出力するやつ
/// </summary>
public interface IAudioService : IDisposable
{
    /// <summary>
    /// この出力先が受け付ける音声フォーマット。これと異なるフォーマットのチャンクはInsertQueueの前に変換する必要がある
    /// </summary>
    IAudioFormat Format { get; }

    /// <summary>
    /// 出力フォーマットを指定のものへ切り替える。
    /// 切り替えられない場合はfalseを返し、Formatは変更しないか、出力可能なフォーマットへ戻す。
    /// </summary>
    /// <returns>指定どおりに切り替えられた場合はtrue</returns>
    public bool EnsureFormat(int sampleRate, int channelCount);

    /// <summary>
    /// 波形を格納した配列とチャンネル数を再生キューにぶち込む
    /// </summary>
    /// <param name="pulse"></param>
    /// <param name="channel"></param>
    public void InsertQueue(IAudioChunk chunk);

    /// <summary>
    /// 再生キューをリセットする
    /// </summary>
    public void ClearQueue();

    /// <summary>
    /// 再生キューに格納されている(1チャンネルあたりの)サンプル数を返す
    /// </summary>
    /// <returns></returns>
    public long GetQueuedSamplesCount();
}
