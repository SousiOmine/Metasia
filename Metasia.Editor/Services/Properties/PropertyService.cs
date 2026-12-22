using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Models;

namespace Metasia.Editor.Services.Properties;

/// <summary>
/// <see cref="IPropertyService"/>の実装。
/// プロパティの定義は<see cref="ObjectPropertyFinder"/>に従い、返す値は型ごとに複製する。
/// UIスレッド以外から呼ばれるとInvalidOperationExceptionを投げる。
/// </summary>
public sealed class PropertyService : IPropertyService
{
    private readonly Func<bool> _isOnUiThread;

    public PropertyService(Func<bool>? isOnUiThread = null)
    {
        _isOnUiThread = isOnUiThread ?? DefaultIsOnUiThread;
    }

    public IReadOnlyList<EditablePropertySnapshot> GetEditableProperties(IMetasiaObject owner)
    {
        EnsureOnUiThread();
        ArgumentNullException.ThrowIfNull(owner);

        List<ObjectPropertyFinder.EditablePropertyInfo> properties = ObjectPropertyFinder.FindEditableProperties(owner);
        var result = new List<EditablePropertySnapshot>(properties.Count);
        foreach (ObjectPropertyFinder.EditablePropertyInfo property in properties)
        {
            result.Add(CreatePropertyInfo(property));
        }
        return result;
    }

    public EditablePropertySnapshot? FindEditableProperty(IMetasiaObject owner, string propertyIdentifier)
    {
        EnsureOnUiThread();
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyIdentifier);

        List<ObjectPropertyFinder.EditablePropertyInfo> properties = ObjectPropertyFinder.FindEditableProperties(owner);
        foreach (ObjectPropertyFinder.EditablePropertyInfo property in properties)
        {
            if (string.Equals(property.Identifier, propertyIdentifier, StringComparison.Ordinal))
            {
                return CreatePropertyInfo(property);
            }
        }
        return null;
    }

    private static EditablePropertySnapshot CreatePropertyInfo(ObjectPropertyFinder.EditablePropertyInfo property)
    {
        string displayName = DisplayTextResolver.ResolvePropertyDisplayName(property);
        return new EditablePropertySnapshot(
            property.Identifier,
            GetKind(property.Type),
            displayName,
            property.DisplayKey,
            property.FallbackText,
            SnapshotValue(property.PropertyValue),
            property.HasValueRange ? property.Min : null,
            property.HasValueRange ? property.Max : null,
            property.HasValueRange ? property.RecommendedMin : null,
            property.HasValueRange ? property.RecommendedMax : null);
    }

    private static PropertyValueKind GetKind(Type type)
    {
        if (type == typeof(string)) return PropertyValueKind.String;
        if (type == typeof(bool)) return PropertyValueKind.Bool;
        if (type == typeof(ColorRgb8)) return PropertyValueKind.Color;
        if (type == typeof(MetaFontParam)) return PropertyValueKind.Font;
        if (type == typeof(LayerTarget)) return PropertyValueKind.LayerTarget;
        if (type == typeof(MetaDoubleParam)) return PropertyValueKind.DoubleParam;
        if (type == typeof(MetaIntParam)) return PropertyValueKind.IntParam;
        if (type == typeof(MetaEnumParam)) return PropertyValueKind.EnumParam;
        if (type == typeof(BlendModeParam)) return PropertyValueKind.BlendMode;
        if (type == typeof(MediaPath)) return PropertyValueKind.MediaPath;
        if (type == typeof(MetaNumberParam<double>)) return PropertyValueKind.NumberParam;
        return PropertyValueKind.Other;
    }

    private static object? SnapshotValue(object? value)
    {
        return value switch
        {
            null => null,
            string or bool => value,
            ColorRgb8 color => color.Clone(),
            MetaFontParam font => font.Clone(),
            LayerTarget layerTarget => layerTarget.Clone(),
            MetaDoubleParam doubleParam => new MetaDoubleParam(doubleParam.Value),
            MetaIntParam intParam => new MetaIntParam(intParam.Value),
            MetaEnumParam enumParam => new MetaEnumParam(enumParam.Options) { SelectedIndex = enumParam.SelectedIndex },
            BlendModeParam blendMode => new BlendModeParam(blendMode.Value),
            MediaPath mediaPath => new MediaPath
            {
                FileName = mediaPath.FileName,
                Directory = mediaPath.Directory,
                Types = (mediaPath.Types ?? Array.Empty<MediaType>()).ToArray()
            },
            MetaNumberParam<double> numberParam => CopyNumberParam(numberParam),
            _ => value
        };
    }

    private static MetaNumberParam<double> CopyNumberParam(MetaNumberParam<double> source)
    {
        return new MetaNumberParam<double>
        {
            IsMovable = source.IsMovable,
            StartPoint = CopyCoordPoint(source.StartPoint),
            EndPoint = CopyCoordPoint(source.EndPoint),
            SerializableParams = source.Params.Select(CopyCoordPoint).ToList()
        };
    }

    private static CoordPoint CopyCoordPoint(CoordPoint point)
    {
        return new CoordPoint
        {
            Id = point.Id,
            Frame = point.Frame,
            Value = point.Value,
            InterpolationLogic = point.InterpolationLogic?.HardCopy() ?? new LinearLogic()
        };
    }

    private void EnsureOnUiThread()
    {
        if (!_isOnUiThread())
        {
            throw new InvalidOperationException("プロパティの読み取りAPIはUIスレッドから呼び出してください。");
        }
    }

    private static bool DefaultIsOnUiThread()
    {
        // アプリ起動前やヘッドレスのテストではAvaloniaのApplicationが存在しないため、その場合は通す
        return Application.Current is null || Dispatcher.UIThread.CheckAccess();
    }
}
