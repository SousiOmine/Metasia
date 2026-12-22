using System;

namespace Metasia.Editor.Services.Projects;

/// <summary>
/// 自動保存ファイルの置き場所と名前。
/// 自動保存データは本体のプロジェクトファイルとは別のファイルへ書き出す。
/// </summary>
public static class ProjectAutoSaveFiles
{
    /// <summary>プロジェクトファイルのパスの末尾に付ける自動保存ファイルの拡張子。</summary>
    public const string Extension = ".autosave";

    /// <summary>
    /// プロジェクトファイルに対応する自動保存ファイルのパスを返す。
    /// </summary>
    /// <param name="fullProjectFilePath">正規化済みのプロジェクトファイルのフルパス</param>
    public static string GetPath(string fullProjectFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullProjectFilePath);
        return fullProjectFilePath + Extension;
    }
}
