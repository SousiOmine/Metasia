using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Sounds;

namespace Metasia.Editor.Services.Audio;

public interface IAudioWaveformService
{
    /// <summary>
    /// 音声ファイルの波形ピークを取得する。同じファイルはキャッシュから返す。
    /// </summary>
    Task<AudioWaveformData?> GetWaveformAsync(string path, CancellationToken cancellationToken = default);
}
