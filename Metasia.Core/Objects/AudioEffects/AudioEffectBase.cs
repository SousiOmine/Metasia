using Metasia.Core.Sounds;

namespace Metasia.Core.Objects.AudioEffects
{
    /// <summary>
    /// 音声エフェクトの基底クラス。プラグインの音声エフェクト型はこの型を継承し、
    /// 公開の引数なしコンストラクターと<see cref="Metasia.Core.Attributes.AudioEffectIdentifierAttribute"/>を用意し、
    /// プラグインではIAudioEffectTypeProviderから型を返す。保存形式は<see cref="Metasia.Core.Objects.Clips.ClipObject"/>と同じ。
    /// </summary>
    public abstract class AudioEffectBase : IAudioEffect
    {
        public string Id { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public abstract IAudioChunk Apply(IAudioChunk input, AudioEffectContext context);
    }
}
