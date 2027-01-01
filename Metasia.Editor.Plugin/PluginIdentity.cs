using System;
using System.Text.RegularExpressions;

namespace Metasia.Editor.Plugin;

/// <summary>
/// プラグインの識別情報。
/// </summary>
public sealed partial class PluginIdentity
{
    /// <summary>プラグイン名の最大文字数。</summary>
    public const int MaxNameLength = 128;

    /// <summary>
    /// 識別情報を作成する。識別子と名前、版の妥当性を検証し、不正な値はArgumentExceptionになる。
    /// </summary>
    /// <param name="identifier">プラグイン識別子。規約は<see cref="PluginIdentifierRules"/>に従う。</param>
    /// <param name="name">表示名。空や空白だけにはできず、128文字以内。</param>
    /// <param name="version">版。1.0や1.0.0、1.0.0-betaのほか、+を付けたビルドメタデータも使える。</param>
    public PluginIdentity(string identifier, string name, string version)
    {
        PluginIdentifierRules.ValidatePluginIdentifier(identifier);

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > MaxNameLength)
        {
            throw new ArgumentException($"プラグイン名は{MaxNameLength}文字以内で指定してください。", nameof(name));
        }

        ValidateVersion(version);

        Identifier = identifier;
        Name = name;
        Version = version;
    }

    /// <summary>プラグインの識別子。</summary>
    public string Identifier { get; }

    /// <summary>プラグインの表示名。</summary>
    public string Name { get; }

    /// <summary>プラグインの版。</summary>
    public string Version { get; }

    public override string ToString()
    {
        return $"{Name} {Version} ({Identifier})";
    }

    private static void ValidateVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version) || !VersionPattern().IsMatch(version))
        {
            throw new ArgumentException("プラグインのバージョンは1.0や1.0.0、1.0.0-betaの形式で指定してください。", nameof(version));
        }

        var numericPart = version.Split(['-', '+'], 2)[0];
        if (!System.Version.TryParse(numericPart, out _))
        {
            throw new ArgumentException("プラグインのバージョンは1.0や1.0.0、1.0.0-betaの形式で指定してください。", nameof(version));
        }
    }

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+){1,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
