using System;
using System.Text.RegularExpressions;

namespace Metasia.Editor.Plugin;

/// <summary>
/// プラグインの識別情報。
/// </summary>
public sealed partial class PluginIdentity
{
    public const int MaxNameLength = 128;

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

    public string Identifier { get; }

    public string Name { get; }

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
