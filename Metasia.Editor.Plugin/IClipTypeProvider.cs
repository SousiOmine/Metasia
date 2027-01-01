using System;
using System.Collections.Generic;

namespace Metasia.Editor.Plugin;

/// <summary>
/// クリップ型を提供するプラグイン。
/// </summary>
public interface IClipTypeProvider : IEditorPlugin
{
    /// <summary>
    /// 提供する型の一覧。プラグインのInitializeAsyncより前に呼ばれることがあるため、初期化処理に依存しないこと。
    /// </summary>
    IEnumerable<Type> GetClipTypes();
}
