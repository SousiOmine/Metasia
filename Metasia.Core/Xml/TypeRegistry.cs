using System.Reflection;
using System.Text;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Coordinate.InterpolationLogic;

namespace Metasia.Core.Xml;

/// <summary>
/// シリアライズ、デシリアライズの際に、文字列の型IDと実際のTypeを対応付ける。
/// 型IDは「プレフィックス:識別子」で、識別子属性を持つ型は属性のIdentifierを使い、
/// 持たない型はクラス名を使う。旧バージョンのクラス名基準の組み込み型IDも参照できる。
/// クラス名が同じ型でも名前空間やアセンブリが異なれば別の型として登録でき、XMLの型名を一意に割り当てる。
/// 複数のスレッドから登録・解除・参照できる。
/// </summary>
public class TypeRegistry
{
    private sealed class RegisteredType
    {
        public RegisteredType(string typeId, Type type, string xmlTypeName)
        {
            TypeId = typeId;
            Type = type;
            XmlTypeName = xmlTypeName;
        }

        public string TypeId { get; }
        public Type Type { get; }
        public string XmlTypeName { get; }
    }

    private readonly object _sync = new();
    private readonly Dictionary<string, RegisteredType> _byTypeId = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, RegisteredType> _byType = new();
    private readonly Dictionary<string, RegisteredType> _byXmlTypeName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type> _legacyTypes = new(StringComparer.Ordinal);
    private long _version;

    /// <summary>
    /// 登録内容が変わるたびに増える値。シリアライザーのキャッシュを無効化するために使う。
    /// </summary>
    internal long Version
    {
        get
        {
            lock (_sync)
            {
                return _version;
            }
        }
    }

    /// <summary>
    /// 型を型IDへ登録する。同じTypeが別の型IDへ、または同じ型IDに別のTypeが登録されていれば前の登録を置き換える。
    /// XMLの型名は登録時に決め、型のXmlType属性やXmlRoot属性は参照しない。
    /// </summary>
    public void Register(string prefix, string typeName, Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        lock (_sync)
        {
            var typeId = prefix + ":" + typeName;
            if (_byType.TryGetValue(type, out var existing))
            {
                if (string.Equals(existing.TypeId, typeId, StringComparison.Ordinal))
                {
                    return;
                }
                RemoveEntry(existing);
            }
            if (_byTypeId.TryGetValue(typeId, out var replaced))
            {
                RemoveEntry(replaced);
            }

            var xmlTypeName = _byXmlTypeName.ContainsKey(type.Name)
                ? CreateUniqueXmlTypeName(typeId)
                : type.Name;
            var entry = new RegisteredType(typeId, type, xmlTypeName);
            _byTypeId[typeId] = entry;
            _byType[type] = entry;
            _byXmlTypeName[xmlTypeName] = entry;
            _version++;
        }
    }

    private void RemoveEntry(RegisteredType entry)
    {
        if (_byTypeId.TryGetValue(entry.TypeId, out var byTypeId) && byTypeId == entry)
        {
            _byTypeId.Remove(entry.TypeId);
        }
        if (_byType.TryGetValue(entry.Type, out var byType) && byType == entry)
        {
            _byType.Remove(entry.Type);
        }
        if (_byXmlTypeName.TryGetValue(entry.XmlTypeName, out var byXmlName) && byXmlName == entry)
        {
            _byXmlTypeName.Remove(entry.XmlTypeName);
        }
        _version++;
    }

    private string CreateUniqueXmlTypeName(string typeId)
    {
        var builder = new StringBuilder(typeId.Length + 1);
        foreach (var c in typeId)
        {
            builder.Append(char.IsLetterOrDigit(c) || c is '_' or '.' or '-' ? c : '_');
        }
        var baseName = builder.ToString();
        if (baseName.Length == 0 || !(char.IsLetter(baseName[0]) || baseName[0] == '_'))
        {
            baseName = "_" + baseName;
        }

        var candidate = baseName;
        for (var suffix = 2; _byXmlTypeName.ContainsKey(candidate); suffix++)
        {
            candidate = baseName + "_" + suffix;
        }
        return candidate;
    }

    public void UnregisterPlugin(string pluginIdentifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginIdentifier);

        lock (_sync)
        {
            var prefix = pluginIdentifier + ":";
            var typeIds = _byTypeId.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            foreach (var typeId in typeIds)
            {
                if (_byTypeId.TryGetValue(typeId, out var entry))
                {
                    RemoveEntry(entry);
                }
            }

            var legacyIds = _legacyTypes.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            foreach (var legacyId in legacyIds)
            {
                _legacyTypes.Remove(legacyId);
            }
            _version++;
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
                    _version++;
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
            return _byTypeId.TryGetValue(typeId, out var entry) ? entry.Type : null;
        }
    }

    public Type? GetType(string typeId)
    {
        lock (_sync)
        {
            if (_byTypeId.TryGetValue(typeId, out var entry))
            {
                return entry.Type;
            }
            if (_legacyTypes.TryGetValue(typeId, out var legacyType))
            {
                return legacyType;
            }
            return null;
        }
    }

    public string? GetTypeId(Type type)
    {
        lock (_sync)
        {
            return _byType.TryGetValue(type, out var entry) ? entry.TypeId : null;
        }
    }

    /// <summary>
    /// 完全な型名に一致する型の正規の型IDを返す。名前空間が異なれば同じクラス名でも区別する。
    /// </summary>
    public string? GetTypeIdByFullName(string fullName)
    {
        lock (_sync)
        {
            return FindByFullName(fullName)?.TypeId;
        }
    }

    /// <summary>
    /// 完全な型名に一致する型を返す。名前空間が異なれば同じクラス名でも区別する。
    /// </summary>
    public Type? GetTypeByFullName(string fullName)
    {
        lock (_sync)
        {
            return FindByFullName(fullName)?.Type;
        }
    }

    private RegisteredType? FindByFullName(string fullName)
    {
        foreach (var entry in _byTypeId.Values)
        {
            if (string.Equals(entry.Type.FullName, fullName, StringComparison.Ordinal))
            {
                return entry;
            }
        }
        return null;
    }

    /// <summary>
    /// XMLのxsi:typeに使う型名を返す。登録されていない型はnullを返す。
    /// クラス名がまだ使われていなければクラス名を返し、重なる型には型IDから作った一意な名前を割り当てる。
    /// 先に登録した型がクラス名を使うため、割り当ては登録順に依存する。
    /// </summary>
    public string? GetXmlTypeName(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        lock (_sync)
        {
            return _byType.TryGetValue(type, out var entry) ? entry.XmlTypeName : null;
        }
    }

    /// <summary>
    /// XMLのxsi:typeの値から型を返す。名前空間違いの同名型は一意なXML型名で区別される。
    /// </summary>
    public Type? GetTypeByXmlTypeName(string xmlTypeName)
    {
        lock (_sync)
        {
            return _byXmlTypeName.TryGetValue(xmlTypeName, out var entry) ? entry.Type : null;
        }
    }

    public Type[] GetAllRegisteredTypes()
    {
        lock (_sync)
        {
            return _byTypeId.Values.Select(entry => entry.Type).Distinct().ToArray();
        }
    }

    /// <summary>
    /// 登録内容の一貫した複製を返す。複数のスレッドが登録・解除しても、呼び出し時点の組合わせをまとめて参照できる。
    /// </summary>
    internal TypeRegistrySnapshot GetSnapshot()
    {
        lock (_sync)
        {
            return new TypeRegistrySnapshot(
                _version,
                _byTypeId.Values.ToDictionary(entry => entry.TypeId, entry => entry.Type, StringComparer.Ordinal),
                _byType.ToDictionary(entry => entry.Key, entry => entry.Value.TypeId),
                _byType.ToDictionary(entry => entry.Key, entry => entry.Value.XmlTypeName),
                _byXmlTypeName.ToDictionary(entry => entry.Key, entry => entry.Value.Type, StringComparer.Ordinal),
                new Dictionary<string, Type>(_legacyTypes, StringComparer.Ordinal));
        }
    }
}

internal sealed class TypeRegistrySnapshot
{
    public TypeRegistrySnapshot(
        long version,
        Dictionary<string, Type> typesByTypeId,
        Dictionary<Type, string> typeIdsByType,
        Dictionary<Type, string> xmlTypeNamesByType,
        Dictionary<string, Type> typesByXmlTypeName,
        Dictionary<string, Type> legacyTypes)
    {
        Version = version;
        TypesByTypeId = typesByTypeId;
        TypeIdsByType = typeIdsByType;
        XmlTypeNamesByType = xmlTypeNamesByType;
        TypesByXmlTypeName = typesByXmlTypeName;
        LegacyTypes = legacyTypes;
    }

    public long Version { get; }
    public Dictionary<string, Type> TypesByTypeId { get; }
    public Dictionary<Type, string> TypeIdsByType { get; }
    public Dictionary<Type, string> XmlTypeNamesByType { get; }
    public Dictionary<string, Type> TypesByXmlTypeName { get; }
    public Dictionary<string, Type> LegacyTypes { get; }

    public IEnumerable<Type> Types => TypesByTypeId.Values.Distinct();

    public Type? GetType(string typeId)
    {
        return TypesByTypeId.TryGetValue(typeId, out var type)
            ? type
            : LegacyTypes.TryGetValue(typeId, out var legacy) ? legacy : null;
    }

    public string? GetTypeId(Type type)
    {
        return TypeIdsByType.TryGetValue(type, out var typeId) ? typeId : null;
    }

    public string? GetXmlTypeName(Type type)
    {
        return XmlTypeNamesByType.TryGetValue(type, out var xmlTypeName) ? xmlTypeName : null;
    }

    public Type? GetTypeByXmlTypeName(string xmlTypeName)
    {
        return TypesByXmlTypeName.TryGetValue(xmlTypeName, out var type) ? type : null;
    }
}
