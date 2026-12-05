using System.Collections.Generic;

namespace Metasia.Editor.Services;

public interface IFontCatalogService
{
    /// <summary>
    /// インストールされているフォントの一覧
    /// </summary>
    IReadOnlyList<string> GetInstalledFonts();

    /// <summary>
    /// 直近で指定したフォント。新しい順に最大5件を返す
    /// </summary>
    IReadOnlyList<string> GetRecentFonts();

    /// <summary>
    /// 指定したフォントを最近使ったフォントの先頭へ移動する
    /// </summary>
    void RegisterRecentFont(string familyName);
}
