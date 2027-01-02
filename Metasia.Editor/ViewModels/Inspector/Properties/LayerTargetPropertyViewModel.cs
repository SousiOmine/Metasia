using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class LayerTargetPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    /// <summary>
    /// 無限レイヤー（全ての下位レイヤーを対象）にするかどうか
    /// </summary>
    public bool IsInfinite
    {
        get => _isInfinite;
        set
        {
            if (_isInfinite == value)
            {
                return;
            }

            var previous = new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
            _isInfinite = value;
            this.RaisePropertyChanged();
            this.RaisePropertyChanged(nameof(IsLayerCountEnabled));

            TryValueEnter(previous);
        }
    }

    /// <summary>
    /// 対象レイヤー数（IsInfinite=falseの場合のみ有効）
    /// </summary>
    public int LayerCount
    {
        get => _layerCount;
        set
        {
            if (_layerCount == value)
            {
                return;
            }

            var previous = new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
            _layerCount = Math.Max(1, value);
            this.RaisePropertyChanged();

            if (!_isInfinite)
            {
                TryValueEnter(previous);
            }
        }
    }

    /// <summary>
    /// LayerCount入力が有効かどうか
    /// </summary>
    public bool IsLayerCountEnabled => !_isInfinite;

    private string _propertyDisplayName = string.Empty;
    private string _propertyIdentifier = string.Empty;
    private bool _isInfinite = true;
    private int _layerCount = 5;
    private ISelectionState _selectionState;
    private IEditingService _editingService;
    private IProjectState _projectState;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;
    private const double _valueEnterThreshold = 0.2;

    private readonly InputDebounceTimer _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private LayerTarget _beforeValue = new LayerTarget();
    private LayerTarget? _pendingValue;
    private List<IMetasiaObject>? _pendingOwners;
    private bool _hasPendingPreview;
    private bool _suppressChangeEvents = false;
    private bool _disposed;

    public LayerTargetPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        LayerTarget target,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _propertyIdentifier = propertyIdentifier;
        _isInfinite = target.IsInfinite;
        _layerCount = target.IsInfinite ? 5 : target.LayerCount;
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;

        _projectState.TimelineChanged += OnTimelineChanged;
        _valueEnterTimer = new InputDebounceTimer(TimeSpan.FromSeconds(_valueEnterThreshold), CommitPendingValue);
    }

    private void OnTimelineChanged()
    {
        RefreshPropertyValue();
    }



    private void RefreshPropertyValue()
    {
        if (_disposed || _isValueEnteringFlag) return;
        var clip = _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (clip is null) return;

        var properties = ObjectPropertyFinder.FindEditableProperties(clip);
        var property = properties.FirstOrDefault(x => x.Identifier == _propertyIdentifier && x.Type == typeof(LayerTarget));
        if (property?.PropertyValue is LayerTarget layerTarget)
        {
            _suppressChangeEvents = true;
            _isInfinite = layerTarget.IsInfinite;
            _layerCount = layerTarget.IsInfinite ? 5 : layerTarget.LayerCount;

            this.RaisePropertyChanged(nameof(IsInfinite));
            this.RaisePropertyChanged(nameof(LayerCount));
            this.RaisePropertyChanged(nameof(IsLayerCountEnabled));
            _suppressChangeEvents = false;
        }
    }

    private void TryValueEnter(LayerTarget previousValue)
    {
        if (_suppressChangeEvents || _disposed)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeValue = previousValue.Clone();
            _pendingOwners = ResolveTargetOwners();
            if (_pendingOwners.Count == 0)
            {
                return;
            }
            _isValueEnteringFlag = true;
        }

        var current = CreateCurrentValue();
        if (AreEqual(current, _beforeValue))
        {
            _valueEnterTimer.Cancel();
            CancelPendingPreview();
            _isValueEnteringFlag = false;
            _pendingOwners = null;
            return;
        }

        _hasPendingPreview = true;
        _pendingValue = current;
        ApplyLayerTargetValue(_pendingOwners, current, preview: true);
        _valueEnterTimer.Restart();
    }

    private LayerTarget CreateCurrentValue()
    {
        return new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
    }

    private void CancelPendingPreview()
    {
        if (!_hasPendingPreview)
        {
            return;
        }

        _hasPendingPreview = false;
        try
        {
            _editingService.CancelPreview();
        }
        catch (Exception ex)
        {
            AppLogging.For(typeof(LayerTargetPropertyViewModel)).LogError(ex, "対象レイヤー指定のプレビューを取り消せませんでした。");
        }
    }

    internal void CommitPendingValue()
    {
        if (!_isValueEnteringFlag)
        {
            return;
        }

        _isValueEnteringFlag = false;
        var owners = _pendingOwners;
        var value = _pendingValue;
        _pendingOwners = null;
        _pendingValue = null;
        if (owners is null || owners.Count == 0 || value is null)
        {
            _hasPendingPreview = false;
            return;
        }

        if (AreEqual(value, _beforeValue))
        {
            CancelPendingPreview();
            return;
        }

        try
        {
            ApplyLayerTargetValue(owners, value, preview: false);
            _hasPendingPreview = false;
        }
        catch (Exception ex)
        {
            CancelPendingPreview();
            _suppressChangeEvents = true;
            _isInfinite = _beforeValue.IsInfinite;
            _layerCount = _beforeValue.IsInfinite ? 5 : _beforeValue.LayerCount;
            _suppressChangeEvents = false;
            this.RaisePropertyChanged(nameof(IsInfinite));
            this.RaisePropertyChanged(nameof(LayerCount));
            this.RaisePropertyChanged(nameof(IsLayerCountEnabled));
            AppLogging.For(typeof(LayerTargetPropertyViewModel)).LogError(ex, "未確定の対象レイヤー指定を確定できませんでした。");
        }
    }

    private bool AreEqual(LayerTarget a, LayerTarget b)
    {
        return a.IsInfinite == b.IsInfinite && a.LayerCount == b.LayerCount;
    }

    private void ApplyLayerTargetValue(List<IMetasiaObject>? owners, LayerTarget value, bool preview)
    {
        if (owners is null || owners.Count == 0)
        {
            return;
        }

        void Apply(IEditSession session)
        {
            foreach (var owner in owners)
            {
                session.SetLayerTarget(owner, _propertyIdentifier, value);
            }
        }

        if (preview)
        {
            _editingService.PreviewEdit("対象レイヤー指定を変更", Apply);
        }
        else
        {
            _editingService.Edit("対象レイヤー指定を変更", Apply);
        }
    }

    private List<IMetasiaObject> ResolveTargetOwners()
    {
        return TimelineInteractor
            .ResolveEditablePropertyTargets(_selectionState, _owner, _propertyIdentifier, typeof(LayerTarget), _allowMultiClipApply)
            .Select(target => target.Owner)
            .ToList();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= OnTimelineChanged;
            try
            {
                CommitPendingValue();
            }
            finally
            {
                _valueEnterTimer.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
