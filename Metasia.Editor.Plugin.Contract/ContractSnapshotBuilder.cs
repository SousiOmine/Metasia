using System.Reflection;

namespace Metasia.Editor.Plugin.Contract;

/// <summary>
/// Plugin と Abstractions の公開型を起点に、シグネチャへ現れる Core の型を閉包として集める。
/// 出力は型ごとのヘッダーと、公開・protected メンバーのシグネチャ行。
/// </summary>
public static class ContractSnapshotBuilder
{
    private const BindingFlags DeclaredMemberFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    public static IReadOnlyList<string> Build()
    {
        var roots = ContractTypeCatalog.PluginAssembly.GetTypes()
            .Concat(ContractTypeCatalog.AbstractionsAssembly.GetTypes())
            .Where(IsContractVisible)
            .Where(type => !ContractTypeCatalog.ExcludedTypeNames.Contains(type.FullName ?? string.Empty))
            .Concat(ContractTypeCatalog.ModelRootTypes)
            .Distinct()
            .ToList();

        var closure = new HashSet<Type>(roots);
        var queue = new Queue<Type>(roots);

        while (queue.Count > 0)
        {
            var type = queue.Dequeue();
            foreach (var referenced in EnumerateSignatureTypes(type))
            {
                var target = NormalizeType(referenced);
                if (!ContractTypeCatalog.IsTargetAssembly(target.Assembly))
                {
                    continue;
                }

                if (ContractTypeCatalog.ExcludedTypeNames.Contains(target.FullName ?? string.Empty))
                {
                    continue;
                }

                if (closure.Add(target))
                {
                    queue.Enqueue(target);
                }
            }
        }

        var lines = new List<string>();
        foreach (var type in closure.OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            lines.Add(DescribeTypeHeader(type));
            lines.AddRange(DescribeMembers(type));
        }

        return lines;
    }

    public static string BuildText()
    {
        return string.Join("\n", Build()) + "\n";
    }

    private static IEnumerable<Type> EnumerateSignatureTypes(Type type)
    {
        if (type.BaseType is not null)
        {
            yield return type.BaseType;
        }

        foreach (var interfaceType in type.GetInterfaces())
        {
            yield return interfaceType;
        }

        foreach (var argument in GetGenericArguments(type))
        {
            yield return argument;
        }

        foreach (var member in GetContractMembers(type))
        {
            switch (member)
            {
                case MethodInfo method:
                    yield return method.ReturnType;
                    foreach (var parameter in method.GetParameters())
                    {
                        yield return parameter.ParameterType;
                    }
                    break;
                case ConstructorInfo constructor:
                    foreach (var parameter in constructor.GetParameters())
                    {
                        yield return parameter.ParameterType;
                    }
                    break;
                case PropertyInfo property:
                    yield return property.PropertyType;
                    break;
                case FieldInfo field:
                    yield return field.FieldType;
                    break;
                case EventInfo eventInfo when eventInfo.EventHandlerType is not null:
                    yield return eventInfo.EventHandlerType;
                    break;
            }
        }
    }

    private static Type NormalizeType(Type type)
    {
        while (type.IsByRef || type.IsArray || type.IsPointer)
        {
            type = type.GetElementType()!;
        }

        return type;
    }

    private static IEnumerable<Type> GetGenericArguments(Type type)
    {
        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                yield return argument;
            }
        }

        if (type.IsArray && type.GetElementType() is { } elementType)
        {
            yield return elementType;
        }

        if (type.IsByRef && type.GetElementType() is { } referencedType)
        {
            yield return referencedType;
        }

        if (type.IsPointer && type.GetElementType() is { } pointedType)
        {
            yield return pointedType;
        }
    }

    private static IEnumerable<MemberInfo> GetContractMembers(Type type)
    {
        foreach (var member in type.GetMembers(DeclaredMemberFlags))
        {
            switch (member)
            {
                case MethodInfo method when !method.IsSpecialName && method.Name != "Finalize" && IsVisible(method):
                    yield return method;
                    break;
                case ConstructorInfo constructor when IsVisible(constructor):
                    yield return constructor;
                    break;
                case PropertyInfo property when IsVisible(property):
                    yield return property;
                    break;
                case FieldInfo field when IsVisible(field):
                    yield return field;
                    break;
                case EventInfo eventInfo when IsVisible(eventInfo):
                    yield return eventInfo;
                    break;
            }
        }
    }

    private static IEnumerable<string> DescribeMembers(Type type)
    {
        var lines = new List<string>();
        foreach (var member in GetContractMembers(type))
        {
            var line = member switch
            {
                MethodInfo method => DescribeMethod(type, method),
                ConstructorInfo constructor => DescribeConstructor(type, constructor),
                PropertyInfo property => DescribeProperty(type, property),
                FieldInfo field => DescribeField(type, field),
                EventInfo eventInfo => DescribeEvent(type, eventInfo),
                _ => string.Empty,
            };

            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        lines.Sort(StringComparer.Ordinal);
        return lines;
    }

    private static string DescribeTypeHeader(Type type)
    {
        var baseType = type.BaseType is null ? "none" : FormatType(type.BaseType);
        var interfaces = type.GetInterfaces()
            .Select(FormatType)
            .OrderBy(name => name, StringComparer.Ordinal);

        return $"TYPE|{FormatType(type)}|base={baseType}|interfaces={string.Join(",", interfaces)}";
    }

    private static string DescribeMethod(Type declaringType, MethodInfo method)
    {
        var parameters = string.Join(",", method.GetParameters().Select(FormatParameter));
        return $"METHOD|{FormatType(declaringType)}|{FormatVisibility(method)}|{FormatType(method.ReturnType)}|{method.Name}({parameters})";
    }

    private static string DescribeConstructor(Type declaringType, ConstructorInfo constructor)
    {
        var parameters = string.Join(",", constructor.GetParameters().Select(FormatParameter));
        return $"CTOR|{FormatType(declaringType)}|{FormatVisibility(constructor)}({parameters})";
    }

    private static string DescribeProperty(Type declaringType, PropertyInfo property)
    {
        var getter = property.GetGetMethod(true) is not null && IsVisible(property.GetGetMethod(true)!) ? "get" : "none";
        var setter = property.GetSetMethod(true) is not null && IsVisible(property.GetSetMethod(true)!) ? "set" : "none";
        return $"PROPERTY|{FormatType(declaringType)}|{FormatType(property.PropertyType)}|{property.Name}|{getter}|{setter}";
    }

    private static string DescribeField(Type declaringType, FieldInfo field)
    {
        return $"FIELD|{FormatType(declaringType)}|{FormatVisibility(field)}|{FormatType(field.FieldType)}|{field.Name}";
    }

    private static string DescribeEvent(Type declaringType, EventInfo eventInfo)
    {
        var handlerType = eventInfo.EventHandlerType is null ? "none" : FormatType(eventInfo.EventHandlerType);
        return $"EVENT|{FormatType(declaringType)}|{handlerType}|{eventInfo.Name}";
    }

    private static string FormatParameter(ParameterInfo parameter)
    {
        var prefix = parameter.ParameterType.IsByRef && parameter.IsOut ? "out " : string.Empty;
        return $"{prefix}{FormatType(parameter.ParameterType)} {parameter.Name}";
    }

    private static string FormatType(Type type)
    {
        if (type.IsByRef)
        {
            return FormatType(type.GetElementType()!) + "&";
        }

        if (type.IsArray)
        {
            return FormatType(type.GetElementType()!) + "[]";
        }

        if (type.IsPointer)
        {
            return FormatType(type.GetElementType()!) + "*";
        }

        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        if (type.IsGenericType)
        {
            var definitionName = type.GetGenericTypeDefinition().FullName ?? type.GetGenericTypeDefinition().Name;
            var arguments = string.Join(",", type.GetGenericArguments().Select(FormatType));
            return $"{definitionName}<{arguments}>";
        }

        return type.FullName ?? type.Name;
    }

    private static bool IsContractVisible(Type type)
    {
        return type.IsPublic || type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamORAssem;
    }

    private static bool IsVisible(MethodBase method)
    {
        return method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;
    }

    private static bool IsVisible(FieldInfo field)
    {
        return field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly;
    }

    private static bool IsVisible(PropertyInfo property)
    {
        var getter = property.GetGetMethod(true);
        var setter = property.GetSetMethod(true);
        return (getter is not null && IsVisible(getter)) || (setter is not null && IsVisible(setter));
    }

    private static bool IsVisible(EventInfo eventInfo)
    {
        var addMethod = eventInfo.GetAddMethod(true);
        return addMethod is not null && IsVisible(addMethod);
    }

    private static string FormatVisibility(MethodBase method)
    {
        if (method.IsPublic)
        {
            return "public";
        }

        if (method.IsFamilyOrAssembly)
        {
            return "protected internal";
        }

        if (method.IsFamily)
        {
            return "protected";
        }

        if (method.IsAssembly)
        {
            return "internal";
        }

        return "private";
    }

    private static string FormatVisibility(FieldInfo field)
    {
        if (field.IsPublic)
        {
            return "public";
        }

        if (field.IsFamilyOrAssembly)
        {
            return "protected internal";
        }

        if (field.IsFamily)
        {
            return "protected";
        }

        if (field.IsAssembly)
        {
            return "internal";
        }

        return "private";
    }
}
