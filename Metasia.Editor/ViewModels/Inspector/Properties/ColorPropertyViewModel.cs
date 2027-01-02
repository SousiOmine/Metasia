using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class ColorPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public Color SelectedColor
    {
        get => _selectedColor;
        set
        {
            if (_selectedColor.Equals(value))
            {
                return;
            }

            var previous = _selectedColor;
            _selectedColor = value;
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
    private string _propertyIdentifier = string.Empty;
    private Color _selectedColor;
    private ColorRgb8 _propertyValue;
    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;
    private const double _valueEnterThreshold = 0.2;

    private readonly InputDebounceTimer _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private Color _beforeColor;
    private Color _pendingColor;
    private List<IMetasiaObject>? _pendingOwners;
    private bool _hasPendingPreview;
    private bool _suppressChangeEvents = false;
    private bool _disposed;

    public ColorPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        ColorRgb8 target,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _propertyIdentifier = propertyIdentifier;
        _propertyValue = target;
        _selectedColor = ToAvaloniaColor(target);
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _valueEnterTimer = new InputDebounceTimer(TimeSpan.FromSeconds(_valueEnterThreshold), CommitPendingValue);
    }

    private void TryValueEnter(Color previousValue)
    {
        if (_suppressChangeEvents || _disposed)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeColor = previousValue;
            _pendingOwners = ResolveTargetOwners();
            if (_pendingOwners.Count == 0)
            {
                return;
            }
            _isValueEnteringFlag = true;
        }

        if (SelectedColor.Equals(_beforeColor))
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
        _pendingColor = SelectedColor;
        ApplyColorValue(_pendingOwners, ToColorRgb8(_pendingColor), preview: true);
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
            AppLogging.For(typeof(ColorPropertyViewModel)).LogError(ex, "色プロパティのプレビューを取り消せませんでした。");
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
        var value = _pendingColor;
        _pendingOwners = null;
        if (owners is null || owners.Count == 0)
        {
            _hasPendingPreview = false;
            return;
        }

        if (value.Equals(_beforeColor))
        {
            CancelPendingPreview();
            return;
        }

        var afterColor = ToColorRgb8(value);
        try
        {
            ApplyColorValue(owners, afterColor, preview: false);
            _propertyValue = afterColor;
            _hasPendingPreview = false;
        }
        catch (Exception ex)
        {
            CancelPendingPreview();
            _suppressChangeEvents = true;
            _selectedColor = _beforeColor;
            _suppressChangeEvents = false;
            this.RaisePropertyChanged(nameof(SelectedColor));
            AppLogging.For(typeof(ColorPropertyViewModel)).LogError(ex, "未確定の色プロパティを確定できませんでした。");
        }
    }

    private void ApplyColorValue(List<IMetasiaObject>? owners, ColorRgb8 value, bool preview)
    {
        if (owners is null || owners.Count == 0)
        {
            return;
        }

        void Apply(IEditSession session)
        {
            foreach (var owner in owners)
            {
                session.SetColor(owner, _propertyIdentifier, value);
            }
        }

        if (preview)
        {
            _editingService.PreviewEdit("色プロパティを変更", Apply);
        }
        else
        {
            _editingService.Edit("色プロパティを変更", Apply);
        }
    }

    private List<IMetasiaObject> ResolveTargetOwners()
    {
        return TimelineInteractor
            .ResolveEditablePropertyTargets(_selectionState, _owner, _propertyIdentifier, typeof(ColorRgb8), _allowMultiClipApply)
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

    private static Color ToAvaloniaColor(ColorRgb8 value)
    {
        return Color.FromRgb(value.R, value.G, value.B);
    }

    private static ColorRgb8 ToColorRgb8(Color value)
    {
        return new ColorRgb8(value.R, value.G, value.B);
    }
}
