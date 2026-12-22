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

/// <summary>
/// 対象レイヤー指定（LayerTarget）の変更を行うコマンド
/// </summary>
public class LayerTargetValueChangeCommand : IEditCommand
{
    public record LayerTargetValueChangeInfo(
        IMetasiaObject TargetObject,
        string PropertyIdentifier,
        LayerTarget OldValue,
        LayerTarget NewValue);

    public string Description => "対象レイヤー指定を変更";

    private readonly IReadOnlyList<LayerTargetValueChangeInfo> _changeInfos;
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, PropertyInfo?>> _propertyCache = new();

    public LayerTargetValueChangeCommand(IEnumerable<LayerTargetValueChangeInfo> changeInfos)
    {
        var list = changeInfos.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("changeInfos is empty");
        }
        _changeInfos = list;
    }

    public void Execute()
    {
        foreach (var changeInfo in _changeInfos)
        {
            var property = ResolveProperty(changeInfo.TargetObject, changeInfo.PropertyIdentifier);
            if (property is null)
            {
                throw new InvalidOperationException($"Property '{changeInfo.PropertyIdentifier}' not found on object type {changeInfo.TargetObject.GetType().Name}");
            }
            property.SetValue(changeInfo.TargetObject, changeInfo.NewValue.Clone());
        }
    }

    public void Undo()
    {
        foreach (var changeInfo in _changeInfos)
        {
            var property = ResolveProperty(changeInfo.TargetObject, changeInfo.PropertyIdentifier);
            if (property is null)
            {
                throw new InvalidOperationException($"Property '{changeInfo.PropertyIdentifier}' not found on object type {changeInfo.TargetObject.GetType().Name}");
            }
            property.SetValue(changeInfo.TargetObject, changeInfo.OldValue.Clone());
        }
    }

    private static PropertyInfo? ResolveProperty(IMetasiaObject target, string propertyIdentifier)
    {
        var type = target.GetType();
        var cache = _propertyCache.GetOrCreateValue(type);
        return cache.GetOrAdd(propertyIdentifier, static (identifier, currentType) =>
        {
            foreach (var property in currentType.GetProperties())
            {
                if (property.PropertyType != typeof(LayerTarget))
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
