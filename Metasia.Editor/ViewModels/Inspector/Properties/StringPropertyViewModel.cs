using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class StringPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public string PropertyValue
    {
        get => _propertyValue;
        set
        {
            if (_propertyValue == value)
            {
                return;
            }

            var previous = _propertyValue;
            _propertyValue = value;
            this.RaisePropertyChanged();

            TryValueEnter(previous);
        }
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    private string _propertyDisplayName = string.Empty;
    private string _propertyValue = string.Empty;
    private string _propertyIdentifier = string.Empty;
    private ISelectionState _selectionState;
    private IEditingService _editingService;
    private IProjectState _projectState;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;
    private const double _valueEnterThreshold = 0.2;

    private readonly InputDebounceTimer _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private string _beforeValue = string.Empty;
    private string _pendingValue = string.Empty;
    private List<IMetasiaObject>? _pendingOwners;
    private bool _hasPendingPreview;
    private bool _suppressChangeEvents = false;
    private bool _disposed;

    public StringPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        string target,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _propertyValue = target;
        _propertyIdentifier = propertyIdentifier;
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _valueEnterTimer = new InputDebounceTimer(TimeSpan.FromSeconds(_valueEnterThreshold), CommitPendingValue);
    }

    private void TryValueEnter(string previousValue)
    {
        if (_suppressChangeEvents || _disposed)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeValue = previousValue;
            _pendingOwners = ResolveTargetOwners();
            if (_pendingOwners.Count == 0)
            {
                return;
            }
            _isValueEnteringFlag = true;
        }

        if (PropertyValue == _beforeValue)
        {
            _valueEnterTimer.Cancel();
            CancelPendingPreview();
            _isValueEnteringFlag = false;
            _pendingOwners = null;
            return;
        }

        ValueChanging();
        _valueEnterTimer.Restart();
    }

    private void ValueChanging()
    {
        if (_pendingOwners is null || _pendingOwners.Count == 0)
        {
            return;
        }

        _hasPendingPreview = true;
        _pendingValue = PropertyValue;
        ApplyStringValue(_pendingOwners, _pendingValue, preview: true);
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
            AppLogging.For(typeof(StringPropertyViewModel)).LogError(ex, "文字列プロパティのプレビューを取り消せませんでした。");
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
        if (owners is null || owners.Count == 0)
        {
            _hasPendingPreview = false;
            return;
        }

        if (value == _beforeValue)
        {
            CancelPendingPreview();
            return;
        }

        try
        {
            ApplyStringValue(owners, value, preview: false);
            _hasPendingPreview = false;
        }
        catch (Exception ex)
        {
            CancelPendingPreview();
            RestoreDisplayedValue();
            AppLogging.For(typeof(StringPropertyViewModel)).LogError(ex, "未確定の文字列プロパティを確定できませんでした。");
        }
    }

    private void RestoreDisplayedValue()
    {
        _suppressChangeEvents = true;
        _propertyValue = _beforeValue;
        _suppressChangeEvents = false;
        this.RaisePropertyChanged(nameof(PropertyValue));
    }

    private void ApplyStringValue(List<IMetasiaObject>? owners, string value, bool preview)
    {
        if (owners is null || owners.Count == 0)
        {
            return;
        }

        void Apply(IEditSession session)
        {
            foreach (var owner in owners)
            {
                session.SetString(owner, _propertyIdentifier, value);
            }
        }

        if (preview)
        {
            _editingService.PreviewEdit("文字列プロパティを変更", Apply);
        }
        else
        {
            _editingService.Edit("文字列プロパティを変更", Apply);
        }
    }

    private List<IMetasiaObject> ResolveTargetOwners()
    {
        return TimelineInteractor
            .ResolveEditablePropertyTargets(_selectionState, _owner, _propertyIdentifier, typeof(string), _allowMultiClipApply)
            .Select(target => target.Owner)
            .ToList();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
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
