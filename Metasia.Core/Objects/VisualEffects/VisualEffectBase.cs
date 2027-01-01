using Metasia.Core.Render;
using SkiaSharp;

namespace Metasia.Core.Objects.VisualEffects
{
    /// <summary>
    /// 視覚エフェクトの基底クラス。プラグインの視覚エフェクト型はこの型を継承し、
    /// 公開の引数なしコンストラクターと<see cref="Metasia.Core.Attributes.VisualEffectIdentifierAttribute"/>を用意し、
    /// プラグインではIVisualEffectTypeProviderから型を返す。保存形式は<see cref="Metasia.Core.Objects.Clips.ClipObject"/>と同じ。
    /// </summary>
    public abstract class VisualEffectBase : IVisualEffect
    {
        public string Id { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public abstract VisualEffectResult Apply(SKImage input, VisualEffectContext context);
    }
}
