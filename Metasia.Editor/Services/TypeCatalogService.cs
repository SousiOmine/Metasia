using System;
using System.Collections.Generic;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Types;

namespace Metasia.Editor.Services;

/// <summary>
/// 組み込み型とプラグイン型をTypeRegistryから読んで型カタログとして提供する。
/// </summary>
public sealed class TypeCatalogService : ITypeCatalog
{
    private readonly TypeRegistry _typeRegistry;

    public TypeCatalogService(TypeRegistry typeRegistry)
    {
        _typeRegistry = typeRegistry ?? throw new ArgumentNullException(nameof(typeRegistry));
    }

    public IReadOnlyList<TypeCatalogEntry> GetTypes()
    {
        return BuildEntries();
    }

    public IReadOnlyList<TypeCatalogEntry> GetTypes(TypeKind kind)
    {
        var filtered = new List<TypeCatalogEntry>();
        foreach (var entry in BuildEntries())
        {
            if (entry.Kind == kind)
            {
                filtered.Add(entry);
            }
        }
        return filtered;
    }

    public TypeCatalogEntry? Find(string typeId)
    {
        if (string.IsNullOrWhiteSpace(typeId))
        {
            return null;
        }

        foreach (var entry in BuildEntries())
        {
            if (string.Equals(entry.TypeId, typeId, StringComparison.Ordinal))
            {
                return entry;
            }
        }
        return null;
    }

    public ClipObject CreateClip(string typeId)
    {
        return TypeCatalogSupport.Create<ClipObject>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.Clip),
            typeId);
    }

    public VisualEffectBase CreateVisualEffect(string typeId)
    {
        return TypeCatalogSupport.Create<VisualEffectBase>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.VisualEffect),
            typeId);
    }

    public AudioEffectBase CreateAudioEffect(string typeId)
    {
        return TypeCatalogSupport.Create<AudioEffectBase>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.AudioEffect),
            typeId);
    }

    private List<TypeCatalogEntry> BuildEntries()
    {
        var entries = new List<TypeCatalogEntry>();
        foreach (var type in _typeRegistry.GetAllRegisteredTypes())
        {
            TypeKind? kind = TypeCatalogSupport.GetKind(type);
            if (kind is null)
            {
                continue;
            }

            string? typeId = _typeRegistry.GetTypeId(type);
            if (typeId is null)
            {
                continue;
            }

            entries.Add(new TypeCatalogEntry(
                typeId,
                kind.Value,
                TypeCatalogSupport.GetDisplayName(type, kind.Value),
                GetPluginIdentifier(typeId)));
        }

        entries.Sort((left, right) => string.CompareOrdinal(left.TypeId, right.TypeId));
        return entries;
    }

    private static string? GetPluginIdentifier(string typeId)
    {
        int colonIndex = typeId.IndexOf(':');
        if (colonIndex <= 0)
        {
            return null;
        }

        string prefix = typeId[..colonIndex];
        if (string.Equals(prefix, TypeCatalogSupport.BuiltInPrefix, StringComparison.Ordinal))
        {
            return null;
        }
        return prefix;
    }
}
