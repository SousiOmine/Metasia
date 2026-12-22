using System.Reflection;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Coordinate.InterpolationLogic;

namespace Metasia.Core.Xml;

/// <summary>
/// シリアライズ、デシリアライズの際に、文字列の型IDと実際のTypeを対応付ける。
/// 型IDは「プレフィックス:識別子」で、識別子属性を持つ型は属性のIdentifierを使い、
/// 持たない型はクラス名を使う。旧バージョンのクラス名基準の組み込み型IDも参照できる。
/// 複数のスレッドから登録・解除・参照できる。
/// </summary>
public class TypeRegistry
{
    private readonly object _sync = new();
    private readonly Dictionary<string, Type> _types = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Type> _legacyTypes = new(StringComparer.Ordinal);

    private readonly Dictionary<Type, string> _typeIds = new();

    private readonly Dictionary<string, string> _typeIdByTypeName = new(StringComparer.Ordinal);

    public void Register(string prefix, string typeName, Type type)
    {
        lock (_sync)
        {
            _types[prefix + ":" + typeName] = type;
            _typeIds[type] = prefix + ":" + typeName;
            _typeIdByTypeName[type.Name] = _typeIds[type];
        }
    }

    public void UnregisterPlugin(string pluginIdentifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginIdentifier);

        lock (_sync)
        {
            var prefix = pluginIdentifier + ":";
            var typeIds = _types.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            foreach (var typeId in typeIds)
            {
                if (_types.Remove(typeId, out var type))
                {
                    _typeIds.Remove(type);
                    _typeIdByTypeName.Remove(type.Name);
                }
            }

            var legacyIds = _legacyTypes.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            foreach (var legacyId in legacyIds)
            {
                _legacyTypes.Remove(legacyId);
            }
        }
    }

    public void RegisterAssemblyTypes(string prefix, Assembly assembly)
    {
        lock (_sync)
        {
            foreach (var type in assembly.GetTypes())
            {
                // 静的クラス、抽象クラス、インターフェースは除外
                if (type.IsAbstract || type.IsInterface)
                    continue;
                // IMetasiaObjectを実装していない型も除外
                if (!typeof(IMetasiaObject).IsAssignableFrom(type) && !typeof(IInterpolationLogic).IsAssignableFrom(type))
                    continue;

                var identifier = GetTypeIdentifier(type) ?? type.Name;
                Register(prefix, identifier, type);

                if (!string.Equals(identifier, type.Name, StringComparison.Ordinal))
                {
                    // 旧バージョンがクラス名で保存した型IDを読み込めるようにする
                    _legacyTypes[prefix + ":" + type.Name] = type;
                }
            }
        }
    }

    private static string? GetTypeIdentifier(Type type)
    {
        return type.GetCustomAttribute<ClipTypeIdentifierAttribute>(inherit: false)?.Identifier
            ?? type.GetCustomAttribute<VisualEffectIdentifierAttribute>(inherit: false)?.Identifier
            ?? type.GetCustomAttribute<AudioEffectIdentifierAttribute>(inherit: false)?.Identifier;
    }

    /// <summary>
    /// 正規の型IDに一致する型を返す。旧バージョンのクラス名基準の型IDは対象外。
    /// </summary>
    public Type? GetRegisteredType(string typeId)
    {
        lock (_sync)
        {
            return _types.TryGetValue(typeId, out var type) ? type : null;
        }
    }

    public Type? GetType(string typeId)
    {
        lock (_sync)
        {
            if (_types.TryGetValue(typeId, out var type))
            {
                return type;
            }
            if (_legacyTypes.TryGetValue(typeId, out type))
            {
                return type;
            }
            return null;
        }
    }

    public string? GetTypeId(Type type)
    {
        lock (_sync)
        {
            if (_typeIds.TryGetValue(type, out var typeId))
            {
                return typeId;
            }
            return null;
        }
    }

    public string? GetTypeIdByTypeName(string typeName)
    {
        lock (_sync)
        {
            if (_typeIdByTypeName.TryGetValue(typeName, out var typeId))
            {
                return typeId;
            }
            return null;
        }
    }

    public Type? GetTypeByTypeName(string typeName)
    {
        lock (_sync)
        {
            var typeId = GetTypeIdByTypeName(typeName);
            return typeId is null ? null : GetType(typeId);
        }
    }

    public Type[] GetAllRegisteredTypes()
    {
        lock (_sync)
        {
            return _types.Values.ToArray();
        }
    }
}
