using System;

namespace Metasia.Editor.Plugin;

/// <summary>
/// プラグインの識別情報。
/// </summary>
public sealed class PluginIdentity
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

        if (string.IsNullOrWhiteSpace(version))
        {
            throw new ArgumentException("プラグインのバージョンは1.0や1.0.0の形式で指定してください。", nameof(version));
        }

        var numericPart = version.Split(['-', '+'], 2)[0];
        if (!System.Version.TryParse(numericPart, out _))
        {
            throw new ArgumentException("プラグインのバージョンは1.0や1.0.0の形式で指定してください。", nameof(version));
        }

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
}
