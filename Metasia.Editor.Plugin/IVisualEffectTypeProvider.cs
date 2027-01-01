using System;
using System.Collections.Generic;

namespace Metasia.Editor.Plugin;

/// <summary>
/// 視覚エフェクト型を提供するプラグイン。
/// </summary>
public interface IVisualEffectTypeProvider : IEditorPlugin
{
    /// <summary>
    /// 提供する型の一覧。プラグインのInitializeAsyncより前に呼ばれることがあるため、初期化処理に依存しないこと。
    /// </summary>
    IEnumerable<Type> GetVisualEffectTypes();
}
