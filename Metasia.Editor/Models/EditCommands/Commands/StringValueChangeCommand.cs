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

namespace Metasia.Editor.Models.EditCommands.Commands;

public class StringValueChangeCommand : IEditCommand
{
    public record StringValueChangeInfo(IMetasiaObject targetObject, string propertyIdentifier, string? oldValue, string newValue);

    public string Description => "文字列プロパティを変更";

    private readonly IEnumerable<StringValueChangeInfo> _changeInfos;
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, PropertyInfo?>> _propertyCache = new();

    public StringValueChangeCommand(IEnumerable<StringValueChangeInfo> changeInfos)
    {
        if (!changeInfos.Any())
        {
            throw new ArgumentException("changeInfos is empty");
        }
        _changeInfos = changeInfos;
    }

    public void Execute()
    {
        foreach (var changeInfo in _changeInfos)
        {
            var property = ResolveProperty(changeInfo.targetObject, changeInfo.propertyIdentifier);
            if (property is not null)
            {
                property.SetValue(changeInfo.targetObject, changeInfo.newValue);
            }
        }
    }

    public void Undo()
    {
        foreach (var changeInfo in _changeInfos)
        {
            var property = ResolveProperty(changeInfo.targetObject, changeInfo.propertyIdentifier);
            if (property is not null)
            {
                property.SetValue(changeInfo.targetObject, changeInfo.oldValue);
            }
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
                if (property.PropertyType != typeof(string))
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
