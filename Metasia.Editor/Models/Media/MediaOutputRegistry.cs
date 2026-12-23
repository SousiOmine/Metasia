using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Models.Media;

/// <summary>
/// 初期化済みのメディア出力プラグインを登録し、出力画面へ読み取り専用の一覧を渡す。
/// 登録と解除はホストが行い、画面からは一覧を変更できない。
/// </summary>
public sealed class MediaOutputRegistry
{
    private readonly object _lock = new();
    private readonly List<RegisteredOutputPlugin> _plugins = [];

    /// <summary>
    /// 登録されている出力プラグインを登録順で返す。
    /// 返した一覧は呼び出し時点の複製であり、要素はプラグイン本体への参照である。
    /// </summary>
    public IReadOnlyList<IMediaOutputPlugin> GetRegisteredPlugins()
    {
        lock (_lock)
        {
            return _plugins.Select(x => x.Plugin).ToArray();
        }
    }

    /// <summary>
    /// 出力プラグインを登録する。同じ識別子のプラグインが登録済みなら置き換える。
    /// </summary>
    public void Register(string pluginIdentifier, IMediaOutputPlugin plugin)
    {
        PluginIdentifierRules.ValidatePluginIdentifier(pluginIdentifier);
        ArgumentNullException.ThrowIfNull(plugin);

        lock (_lock)
        {
            int index = _plugins.FindIndex(x => string.Equals(x.Identifier, pluginIdentifier, StringComparison.Ordinal));
            var entry = new RegisteredOutputPlugin(pluginIdentifier, plugin);
            if (index >= 0)
            {
                _plugins[index] = entry;
            }
            else
            {
                _plugins.Add(entry);
            }
        }
    }

    /// <summary>
    /// 指定した識別子の出力プラグインの登録を解除する。登録されていなければ何もしない。
    /// </summary>
    public void Unregister(string pluginIdentifier)
    {
        PluginIdentifierRules.ValidatePluginIdentifier(pluginIdentifier);

        lock (_lock)
        {
            _plugins.RemoveAll(x => string.Equals(x.Identifier, pluginIdentifier, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// 登録されている出力プラグインをすべて解除する。
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _plugins.Clear();
        }
    }

    private sealed record RegisteredOutputPlugin(string Identifier, IMediaOutputPlugin Plugin);
}
