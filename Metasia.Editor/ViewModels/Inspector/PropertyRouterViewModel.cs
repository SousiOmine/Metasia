using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Editor.ViewModels.Inspector.Properties;
using Metasia.Editor.Views.Inspector.Properties;
using ReactiveUI;
using Metasia.Core.Coordinate;
using System;
using Metasia.Editor.Abstractions.States;
using Metasia.Core.Media;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Render;
using Metasia.Editor.Models;

namespace Metasia.Editor.ViewModels.Inspector;

public class PropertyRouterViewModel : ViewModelBase
{
    public bool IsMetaNumberParamProperty
    {
        get => _isMetaNumberParamProperty;
        set => this.RaiseAndSetIfChanged(ref _isMetaNumberParamProperty, value);
    }
    public MetaNumberParamPropertyViewModel? MetaNumberParamPropertyVm
    {
        get => _metaNumberParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _metaNumberParamPropertyVm, value);
    }
    public bool IsMediaPathProperty
    {
        get => _isMediaPathProperty;
        set => this.RaiseAndSetIfChanged(ref _isMediaPathProperty, value);
    }
    public MediaPathPropertyViewModel? MediaPathPropertyVm
    {
        get => _mediaPathPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _mediaPathPropertyVm, value);
    }
    public bool IsStringProperty
    {
        get => _isStringProperty;
        set => this.RaiseAndSetIfChanged(ref _isStringProperty, value);
    }
    public StringPropertyViewModel? StringPropertyVm
    {
        get => _stringPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _stringPropertyVm, value);
    }
    public bool IsFontProperty
    {
        get => _isFontProperty;
        set => this.RaiseAndSetIfChanged(ref _isFontProperty, value);
    }
    public MetaFontParamPropertyViewModel? FontPropertyVm
    {
        get => _metaFontParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _metaFontParamPropertyVm, value);
    }
    public bool IsMetaDoubleParamProperty
    {
        get => _isMetaDoubleParamProperty;
        set => this.RaiseAndSetIfChanged(ref _isMetaDoubleParamProperty, value);
    }
    public MetaDoubleParamPropertyViewModel? MetaDoubleParamPropertyVm
    {
        get => _metaDoubleParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _metaDoubleParamPropertyVm, value);
    }
    public bool IsMetaEnumParamProperty
    {
        get => _isMetaEnumParamProperty;
        set => this.RaiseAndSetIfChanged(ref _isMetaEnumParamProperty, value);
    }
    public MetaEnumParamPropertyViewModel? MetaEnumParamPropertyVm
    {
        get => _metaEnumParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _metaEnumParamPropertyVm, value);
    }
    public bool IsColorProperty
    {
        get => _isColorProperty;
        set => this.RaiseAndSetIfChanged(ref _isColorProperty, value);
    }
    public ColorPropertyViewModel? ColorPropertyVm
    {
        get => _colorPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _colorPropertyVm, value);
    }
    public bool IsLayerTargetProperty
    {
        get => _isLayerTargetProperty;
        set => this.RaiseAndSetIfChanged(ref _isLayerTargetProperty, value);
    }
    public LayerTargetPropertyViewModel? LayerTargetPropertyVm
    {
        get => _layerTargetPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _layerTargetPropertyVm, value);
    }
    public bool IsBlendModeParamProperty
    {
        get => _isBlendModeParamProperty;
        set => this.RaiseAndSetIfChanged(ref _isBlendModeParamProperty, value);
    }
    public BlendModeParamPropertyViewModel? BlendModeParamPropertyVm
    {
        get => _blendModeParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _blendModeParamPropertyVm, value);
    }
    public bool IsBoolProperty
    {
        get => _isBoolProperty;
        set => this.RaiseAndSetIfChanged(ref _isBoolProperty, value);
    }
    public bool IsIntParamProperty
    {
        get => _isIntParamProperty;
        set => this.RaiseAndSetIfChanged(ref _isIntParamProperty, value);
    }
    public BoolPropertyViewModel? BoolPropertyVm
    {
        get => _boolPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _boolPropertyVm, value);
    }
    public IntParamPropertyViewModel? IntParamPropertyVm
    {
        get => _intParamPropertyVm;
        set => this.RaiseAndSetIfChanged(ref _intParamPropertyVm, value);
    }
    public string PlaceholderText
    {
        get => _placeholderText;
        set => this.RaiseAndSetIfChanged(ref _placeholderText, value);
    }

    public bool UsePlaceholder
    {
        get => _usePlaceholder;
        set => this.RaiseAndSetIfChanged(ref _usePlaceholder, value);
    }

    private string _placeholderText = string.Empty;
    private MetaNumberParamPropertyViewModel? _metaNumberParamPropertyVm;
    private MediaPathPropertyViewModel? _mediaPathPropertyVm;
    private StringPropertyViewModel? _stringPropertyVm;
    private MetaFontParamPropertyViewModel? _metaFontParamPropertyVm;
    private MetaDoubleParamPropertyViewModel? _metaDoubleParamPropertyVm;
    private MetaEnumParamPropertyViewModel? _metaEnumParamPropertyVm;
    private ColorPropertyViewModel? _colorPropertyVm;
    private LayerTargetPropertyViewModel? _layerTargetPropertyVm;
    private BlendModeParamPropertyViewModel? _blendModeParamPropertyVm;
    private BoolPropertyViewModel? _boolPropertyVm;
    private IntParamPropertyViewModel? _intParamPropertyVm;
    private bool _isMetaNumberParamProperty = false;
    private bool _isMediaPathProperty = false;
    private bool _isStringProperty = false;
    private bool _isFontProperty = false;
    private bool _isMetaDoubleParamProperty = false;
    private bool _isMetaEnumParamProperty = false;
    private bool _isColorProperty = false;
    private bool _isLayerTargetProperty = false;
    private bool _isBlendModeParamProperty = false;
    private bool _isBoolProperty = false;
    private bool _isIntParamProperty = false;
    private bool _usePlaceholder;
    private ObjectPropertyFinder.EditablePropertyInfo _propertyInfo;
    private bool _disposed;
    private readonly bool _allowMultiClipApply;
    private readonly IMetaNumberParamPropertyViewModelFactory _metaNumberParamPropertyViewModelFactory;
    private readonly IMediaPathPropertyViewModelFactory _mediaPathPropertyViewModelFactory;
    private readonly IStringPropertyViewModelFactory _stringPropertyViewModelFactory;
    private readonly IMetaDoubleParamPropertyViewModelFactory _metaDoubleParamPropertyViewModelFactory;
    private readonly IMetaEnumParamPropertyViewModelFactory _metaEnumParamPropertyViewModelFactory;
    private readonly IMetaFontParamPropertyViewModelFactory _metaFontParamPropertyViewModelFactory;
    private readonly IColorPropertyViewModelFactory _colorPropertyViewModelFactory;
    private readonly ILayerTargetPropertyViewModelFactory _layerTargetPropertyViewModelFactory;
    private readonly IBlendModeParamPropertyViewModelFactory _blendModeParamPropertyViewModelFactory;
    private readonly IBoolPropertyViewModelFactory _boolPropertyViewModelFactory;
    private readonly IIntParamPropertyViewModelFactory _intParamPropertyViewModelFactory;
    private readonly IProjectState _projectState;
    public PropertyRouterViewModel(
        ObjectPropertyFinder.EditablePropertyInfo propertyInfo,
        bool allowMultiClipApply,
        IMetaNumberParamPropertyViewModelFactory metaNumberParamPropertyViewModelFactory,
        IMediaPathPropertyViewModelFactory mediaPathPropertyViewModelFactory,
        IStringPropertyViewModelFactory stringPropertyViewModelFactory,
        IMetaDoubleParamPropertyViewModelFactory metaDoubleParamPropertyViewModelFactory,
        IMetaEnumParamPropertyViewModelFactory metaEnumParamPropertyViewModelFactory,
        IMetaFontParamPropertyViewModelFactory metaFontParamPropertyViewModelFactory,
        IColorPropertyViewModelFactory colorPropertyViewModelFactory,
        ILayerTargetPropertyViewModelFactory layerTargetPropertyViewModelFactory,
        IBlendModeParamPropertyViewModelFactory blendModeParamPropertyViewModelFactory,
        IBoolPropertyViewModelFactory boolPropertyViewModelFactory,
        IIntParamPropertyViewModelFactory intParamPropertyViewModelFactory,
        IProjectState projectState)
    {
        ArgumentNullException.ThrowIfNull(propertyInfo);
        ArgumentNullException.ThrowIfNull(metaNumberParamPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(mediaPathPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(stringPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(metaDoubleParamPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(metaEnumParamPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(metaFontParamPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(colorPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(layerTargetPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(blendModeParamPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(boolPropertyViewModelFactory);
        ArgumentNullException.ThrowIfNull(projectState);
        _metaNumberParamPropertyViewModelFactory = metaNumberParamPropertyViewModelFactory;
        _mediaPathPropertyViewModelFactory = mediaPathPropertyViewModelFactory;
        _stringPropertyViewModelFactory = stringPropertyViewModelFactory;
        _metaDoubleParamPropertyViewModelFactory = metaDoubleParamPropertyViewModelFactory;
        _metaEnumParamPropertyViewModelFactory = metaEnumParamPropertyViewModelFactory;
        _metaFontParamPropertyViewModelFactory = metaFontParamPropertyViewModelFactory;
        _colorPropertyViewModelFactory = colorPropertyViewModelFactory;
        _layerTargetPropertyViewModelFactory = layerTargetPropertyViewModelFactory;
        _blendModeParamPropertyViewModelFactory = blendModeParamPropertyViewModelFactory;
        _boolPropertyViewModelFactory = boolPropertyViewModelFactory;
        _intParamPropertyViewModelFactory = intParamPropertyViewModelFactory;
        _projectState = projectState;
        _propertyInfo = propertyInfo;
        _allowMultiClipApply = allowMultiClipApply;
        _projectState.TimelineChanged += OnTimelineChanged;


        RestructureProperty();

    }

    private void RestructureProperty()
    {
        var displayName = DisplayTextResolver.ResolvePropertyDisplayName(_propertyInfo);
        var owner = _propertyInfo.OwnerObject;

        if (_propertyInfo.Type == typeof(MetaNumberParam<double>))
        {
            if (MetaNumberParamPropertyVm is null)
            {
                if (_propertyInfo.Min is null || _propertyInfo.Max is null || _propertyInfo.RecommendedMin is null || _propertyInfo.RecommendedMax is null)
                {
                    MetaNumberParamPropertyVm = _metaNumberParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, (MetaNumberParam<double>)_propertyInfo.PropertyValue!, allowMultiClipApply: _allowMultiClipApply, owner: owner);
                }
                else
                {
                    MetaNumberParamPropertyVm = _metaNumberParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, (MetaNumberParam<double>)_propertyInfo.PropertyValue!, _propertyInfo.Min.Value, _propertyInfo.Max.Value, _propertyInfo.RecommendedMin.Value, _propertyInfo.RecommendedMax.Value, _allowMultiClipApply, owner);
                }
                MetaNumberParamPropertyVm.PropertyDisplayName = displayName;
                IsMetaNumberParamProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(MediaPath))
        {
            if (MediaPathPropertyVm is null)
            {
                MediaPathPropertyVm = _mediaPathPropertyViewModelFactory.Create(_propertyInfo.Identifier, (MediaPath)_propertyInfo.PropertyValue!, allowMultiClipApply: _allowMultiClipApply, owner: owner);
                MediaPathPropertyVm.PropertyDisplayName = displayName;
                IsMediaPathProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(string))
        {
            if (StringPropertyVm is null)
            {
                StringPropertyVm = _stringPropertyViewModelFactory.Create(_propertyInfo.Identifier, (string)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                StringPropertyVm.PropertyDisplayName = displayName;
                IsStringProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(MetaFontParam))
        {
            if (FontPropertyVm is null)
            {
                FontPropertyVm = _metaFontParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, (MetaFontParam)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                FontPropertyVm.PropertyDisplayName = displayName;
                IsFontProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(MetaDoubleParam))
        {
            if (MetaDoubleParamPropertyVm is null)
            {
                var min = _propertyInfo.Min ?? double.MinValue;
                var max = _propertyInfo.Max ?? double.MaxValue;
                var recommendMin = _propertyInfo.RecommendedMin ?? min;
                var recommendMax = _propertyInfo.RecommendedMax ?? max;
                var metaDoubleParam = (MetaDoubleParam)_propertyInfo.PropertyValue!;
                MetaDoubleParamPropertyVm = _metaDoubleParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, metaDoubleParam, min, max, recommendMin, recommendMax, _allowMultiClipApply, owner);
                MetaDoubleParamPropertyVm.PropertyDisplayName = displayName;
                IsMetaDoubleParamProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(MetaEnumParam))
        {
            if (MetaEnumParamPropertyVm is null)
            {
                MetaEnumParamPropertyVm = _metaEnumParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, (MetaEnumParam)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                MetaEnumParamPropertyVm.PropertyDisplayName = displayName;
                IsMetaEnumParamProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(ColorRgb8))
        {
            if (ColorPropertyVm is null)
            {
                ColorPropertyVm = _colorPropertyViewModelFactory.Create(_propertyInfo.Identifier, (ColorRgb8)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                ColorPropertyVm.PropertyDisplayName = displayName;
                IsColorProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(LayerTarget))
        {
            if (LayerTargetPropertyVm is null)
            {
                LayerTargetPropertyVm = _layerTargetPropertyViewModelFactory.Create(_propertyInfo.Identifier, (LayerTarget)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                LayerTargetPropertyVm.PropertyDisplayName = displayName;
                IsLayerTargetProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(BlendModeParam))
        {
            if (BlendModeParamPropertyVm is null)
            {
                BlendModeParamPropertyVm = _blendModeParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, (BlendModeParam)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                BlendModeParamPropertyVm.PropertyDisplayName = displayName;
                IsBlendModeParamProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(bool))
        {
            if (BoolPropertyVm is null)
            {
                BoolPropertyVm = _boolPropertyViewModelFactory.Create(_propertyInfo.Identifier, (bool)_propertyInfo.PropertyValue!, _allowMultiClipApply, owner);
                BoolPropertyVm.PropertyDisplayName = displayName;
                IsBoolProperty = true;
                UsePlaceholder = false;
            }
        }
        else if (_propertyInfo.Type == typeof(MetaIntParam))
        {
            if (IntParamPropertyVm is null)
            {
                var min = _propertyInfo.Min.HasValue ? (int)_propertyInfo.Min.Value : int.MinValue;
                var max = _propertyInfo.Max.HasValue ? (int)_propertyInfo.Max.Value : int.MaxValue;
                var recommendMin = _propertyInfo.RecommendedMin.HasValue ? (int)_propertyInfo.RecommendedMin.Value : min;
                var recommendMax = _propertyInfo.RecommendedMax.HasValue ? (int)_propertyInfo.RecommendedMax.Value : max;
                var intParam = (MetaIntParam)_propertyInfo.PropertyValue!;
                IntParamPropertyVm = _intParamPropertyViewModelFactory.Create(_propertyInfo.Identifier, intParam, min, max, recommendMin, recommendMax, _allowMultiClipApply, owner);
                IntParamPropertyVm.PropertyDisplayName = displayName;
                IsIntParamProperty = true;
                UsePlaceholder = false;
            }
        }
        else
        {
            PlaceholderText = displayName + " " + _propertyInfo.Type;
            UsePlaceholder = true;
        }
    }

    private void OnTimelineChanged()
    {
        if (_disposed) return;
        RestructureProperty();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= OnTimelineChanged;
            MetaNumberParamPropertyVm?.Dispose();
            MediaPathPropertyVm?.Dispose();
            StringPropertyVm?.Dispose();
            FontPropertyVm?.Dispose();
            MetaDoubleParamPropertyVm?.Dispose();
            MetaEnumParamPropertyVm?.Dispose();
            ColorPropertyVm?.Dispose();
            LayerTargetPropertyVm?.Dispose();
            BlendModeParamPropertyVm?.Dispose();
            BoolPropertyVm?.Dispose();
            IntParamPropertyVm?.Dispose();
        }

        base.Dispose(disposing);
    }

}
