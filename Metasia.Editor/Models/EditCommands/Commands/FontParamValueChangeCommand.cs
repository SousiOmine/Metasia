using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Abstractions.EditCommands;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;

namespace Metasia.Editor.Models.EditCommands.Commands;

public class FontParamValueChangeCommand : IEditCommand
{
    public record FontParamValueChangeInfo(IMetasiaObject TargetObject, string PropertyIdentifier, MetaFontParam BeforeValue, MetaFontParam AfterValue);

    public string Description => "フォント設定の変更";

    private readonly IEnumerable<FontParamValueChangeInfo> _changeInfos;

    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, PropertyInfo?>> PropertyCache = new();

    public FontParamValueChangeCommand(IEnumerable<FontParamValueChangeInfo> changeInfos)
    {
        if (changeInfos is null || !changeInfos.Any())
        {
            throw new ArgumentException("changeInfos is empty", nameof(changeInfos));
        }
        _changeInfos = changeInfos;
    }

    public void Execute()
    {
        foreach (var info in _changeInfos)
        {
            ApplyPropertyValue(info.TargetObject, info.PropertyIdentifier, info.AfterValue);
        }
    }

    public void Undo()
    {
        foreach (var info in _changeInfos)
        {
            ApplyPropertyValue(info.TargetObject, info.PropertyIdentifier, info.BeforeValue);
        }
    }

    private static void ApplyPropertyValue(IMetasiaObject target, string propertyIdentifier, MetaFontParam value)
    {
        var property = ResolveProperty(target, propertyIdentifier);
        if (property is null)
        {
            throw new InvalidOperationException(
                $"プロパティ '{propertyIdentifier}' をオブジェクト '{target.Id}' (型: {target.GetType().Name}) で解決できません。");
        }
        property.SetValue(target, value.Clone());
    }

    private static PropertyInfo? ResolveProperty(IMetasiaObject target, string propertyIdentifier)
    {
        var type = target.GetType();
        var cache = PropertyCache.GetOrCreateValue(type);
        return cache.GetOrAdd(propertyIdentifier, static (identifier, currentType) =>
        {
            foreach (var property in currentType.GetProperties())
            {
                if (property.PropertyType != typeof(MetaFontParam))
                {
                    continue;
                }

                if (Attribute.GetCustomAttribute(property, typeof(EditablePropertyAttribute)) is not EditablePropertyAttribute attribute)
                {
                    continue;
                }

                if (attribute.PropertyIdentifier == identifier)
                {
                    return property;
                }
            }

            return null;
        }, type);
    }
}
