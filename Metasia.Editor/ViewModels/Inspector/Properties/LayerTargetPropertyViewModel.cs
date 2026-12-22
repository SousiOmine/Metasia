using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Timers;
using Avalonia.Threading;
using Metasia.Core.Objects;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class LayerTargetPropertyViewModel : ViewModelBase, IDisposable
{
    private bool _disposed = false;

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

            var current = new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
            TryValueEnter(previous, current);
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
                var current = new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
                TryValueEnter(previous, current);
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
    private IEditCommandManager _editCommandManager;
    private IEditingService _editingService;
    private IProjectState _projectState;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;
    private const double _valueEnterThreshold = 0.2;

    private Timer? _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private LayerTarget _beforeValue = new LayerTarget();
    private bool _suppressChangeEvents = false;

    public LayerTargetPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditCommandManager editCommandManager,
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
        _editCommandManager = editCommandManager;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;

        // プロジェクトの変更を検知してプロパティ値を更新
        _projectState.TimelineChanged += OnTimelineChanged;
    }

    private void OnTimelineChanged()
    {
        RefreshPropertyValue();
    }



    private void RefreshPropertyValue()
    {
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

    private void TryValueEnter(LayerTarget previousValue, LayerTarget currentValue)
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeValue = previousValue.Clone();
            _isValueEnteringFlag = true;
        }

        EnsureValueEnterTimer();
        ValueChanging(currentValue);

        if (_valueEnterTimer is not null)
        {
            _valueEnterTimer.Stop();
            _valueEnterTimer.Start();
        }
    }

    private void EnsureValueEnterTimer()
    {
        if (_valueEnterTimer is not null)
        {
            return;
        }

        _valueEnterTimer = new Timer(_valueEnterThreshold * 1000)
        {
            AutoReset = false
        };
        _valueEnterTimer.Elapsed += (_, _) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var currentValue = new LayerTarget { IsInfinite = _isInfinite, LayerCount = _layerCount };
                if (!AreEqual(currentValue, _beforeValue))
                {
                    UpdateLayerTargetValue(_beforeValue, currentValue);
                }

                _isValueEnteringFlag = false;
            });
        };
    }

    private bool AreEqual(LayerTarget a, LayerTarget b)
    {
        return a.IsInfinite == b.IsInfinite && a.LayerCount == b.LayerCount;
    }

    private void ValueChanging(LayerTarget currentValue)
    {
        PreviewUpdateLayerTargetValue(_beforeValue, currentValue);
    }

    private void UpdateLayerTargetValue(LayerTarget beforeValue, LayerTarget value)
    {
        var owners = GetTargetOwners().ToList();
        if (owners.Count == 0)
        {
            return;
        }

        _editingService.Edit("対象レイヤー指定を変更", session =>
        {
            foreach (var owner in owners)
            {
                session.SetLayerTarget(owner, _propertyIdentifier, value);
            }
        });
    }

    private IEnumerable<IMetasiaObject> GetTargetOwners()
    {
        if (_allowMultiClipApply)
        {
            foreach (var clip in _selectionState.SelectedClips)
            {
                var target = TimelineInteractor.FindEditablePropertyTargetInClip(clip, _propertyIdentifier, typeof(LayerTarget));
                if (target is not null)
                {
                    yield return target.Owner;
                }
            }
            yield break;
        }

        var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (owner is null)
        {
            yield break;
        }

        var single = TimelineInteractor.FindEditablePropertyTarget(owner, _propertyIdentifier, typeof(LayerTarget));
        if (single is not null)
        {
            yield return single.Owner;
        }
    }

    private void PreviewUpdateLayerTargetValue(LayerTarget beforeValue, LayerTarget value)
    {
        var command = CreateLayerTargetValueChangeCommand(beforeValue, value);
        if (command is not null)
        {
            _editCommandManager.PreviewExecute(command);
        }
    }

    private IEditCommand? CreateLayerTargetValueChangeCommand(LayerTarget beforeValue, LayerTarget value)
    {
        if (_allowMultiClipApply)
        {
            return TimelineInteractor.CreateLayerTargetValueChangeCommand(
                _propertyIdentifier,
                beforeValue,
                value,
                _selectionState.SelectedClips);
        }

        var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (owner is null) return null;

        return new LayerTargetValueChangeCommand([new LayerTargetValueChangeCommand.LayerTargetValueChangeInfo(
            owner, _propertyIdentifier, beforeValue.Clone(), value.Clone())]);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                // イベント購読を解除
                if (_projectState != null)
                {
                    _projectState.TimelineChanged -= OnTimelineChanged;
                }

                // タイマーを破棄
                if (_valueEnterTimer != null)
                {
                    _valueEnterTimer.Stop();
                    _valueEnterTimer.Dispose();
                    _valueEnterTimer = null;
                }
            }

            _disposed = true;
        }
    }
}
