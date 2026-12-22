using System;
using System.Reflection;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.Models;

namespace Metasia.Editor.Services;

/// <summary>
/// 型カタログと編集セッションで共用する、型の種類判定と生成の処理。
/// </summary>
internal static class TypeCatalogSupport
{
    internal const string BuiltInPrefix = "metasia/core";

    public static TypeKind? GetKind(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.IsAbstract || !type.IsClass || typeof(IUnknownMetasiaObject).IsAssignableFrom(type))
        {
            return null;
        }

        if (typeof(ClipObject).IsAssignableFrom(type) && type.GetCustomAttribute<ClipTypeIdentifierAttribute>(inherit: false) is not null)
        {
            return TypeKind.Clip;
        }
        if (typeof(VisualEffectBase).IsAssignableFrom(type) && type.GetCustomAttribute<VisualEffectIdentifierAttribute>(inherit: false) is not null)
        {
            return TypeKind.VisualEffect;
        }
        if (typeof(AudioEffectBase).IsAssignableFrom(type) && type.GetCustomAttribute<AudioEffectIdentifierAttribute>(inherit: false) is not null)
        {
            return TypeKind.AudioEffect;
        }
        return null;
    }

    public static Type ResolveType(TypeRegistry registry, string typeId, TypeKind expectedKind)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);

        Type? type = registry.GetRegisteredType(typeId);
        if (type is null)
        {
            throw new ArgumentException($"型ID '{typeId}' は登録されていません。", nameof(typeId));
        }

        TypeKind? kind = GetKind(type);
        if (kind != expectedKind)
        {
            throw new ArgumentException($"型ID '{typeId}' は{DescribeKind(expectedKind)}の型ではありません。", nameof(typeId));
        }

        return type;
    }

    public static T Create<T>(Type type, string typeId) where T : class, IMetasiaObject
    {
        object? instance;
        try
        {
            instance = Activator.CreateInstance(type);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"型ID '{typeId}' のインスタンスを生成できませんでした。{ex.Message}", ex);
        }

        if (instance is not T typed)
        {
            throw new InvalidOperationException($"型ID '{typeId}' のインスタンスを生成できませんでした。");
        }

        typed.Id = Guid.NewGuid().ToString();
        return typed;
    }

    public static string GetDisplayName(Type type, TypeKind kind)
    {
        return kind switch
        {
            TypeKind.Clip => DisplayTextResolver.ResolveClipDisplayName(type),
            TypeKind.VisualEffect => DisplayTextResolver.ResolveVisualEffectDisplayName(type),
            TypeKind.AudioEffect => DisplayTextResolver.ResolveAudioEffectDisplayName(type),
            _ => type.Name
        };
    }

    private static string DescribeKind(TypeKind kind) => kind switch
    {
        TypeKind.Clip => "クリップ",
        TypeKind.VisualEffect => "視覚エフェクト",
        TypeKind.AudioEffect => "音声エフェクト",
        _ => kind.ToString()
    };
}
