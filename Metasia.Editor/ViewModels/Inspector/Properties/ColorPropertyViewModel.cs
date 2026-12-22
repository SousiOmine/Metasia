using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Timers;
using Avalonia.Media;
using Avalonia.Threading;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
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
    private readonly IEditCommandManager _editCommandManager;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;
    private const double _valueEnterThreshold = 0.2;

    private Timer? _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private Color _beforeColor;
    private bool _suppressChangeEvents = false;

    public ColorPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditCommandManager editCommandManager,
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
        _editCommandManager = editCommandManager;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
    }

    private void TryValueEnter(Color previousValue)
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeColor = previousValue;
            _isValueEnteringFlag = true;
        }

        if (SelectedColor.Equals(_beforeColor))
        {
            _isValueEnteringFlag = false;
            return;
        }

        EnsureValueEnterTimer();
        ValueChanging();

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
                if (!SelectedColor.Equals(_beforeColor))
                {
                    UpdateColorValue(_beforeColor, SelectedColor);
                }

                _isValueEnteringFlag = false;
            });
        };
    }

    private void ValueChanging()
    {
        PreviewUpdateColorValue(_beforeColor, SelectedColor);
    }

    private void UpdateColorValue(Color beforeValue, Color value)
    {
        var beforeColor = ToColorRgb8(beforeValue);
        var afterColor = ToColorRgb8(value);
        _propertyValue = afterColor;

        var owners = GetTargetOwners().ToList();
        if (owners.Count == 0)
        {
            return;
        }

        _editingService.Edit("色プロパティを変更", session =>
        {
            foreach (var owner in owners)
            {
                session.SetColor(owner, _propertyIdentifier, afterColor);
            }
        });
    }

    private IEnumerable<IMetasiaObject> GetTargetOwners()
    {
        if (_allowMultiClipApply)
        {
            foreach (var clip in _selectionState.SelectedClips)
            {
                var target = TimelineInteractor.FindEditablePropertyTargetInClip(clip, _propertyIdentifier, typeof(ColorRgb8));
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

        var single = TimelineInteractor.FindEditablePropertyTarget(owner, _propertyIdentifier, typeof(ColorRgb8));
        if (single is not null)
        {
            yield return single.Owner;
        }
    }

    private void PreviewUpdateColorValue(Color beforeValue, Color value)
    {
        var beforeColor = ToColorRgb8(beforeValue);
        var afterColor = ToColorRgb8(value);

        var command = CreateColorValueChangeCommand(beforeColor, afterColor);
        if (command is not null)
        {
            _editCommandManager.PreviewExecute(command);
        }
    }

    private IEditCommand? CreateColorValueChangeCommand(ColorRgb8 beforeValue, ColorRgb8 value)
    {
        if (_allowMultiClipApply)
        {
            return TimelineInteractor.CreateColorValueChangeCommand(
                _propertyIdentifier,
                beforeValue,
                value,
                _selectionState.SelectedClips);
        }

        var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (owner is null) return null;

        return new ColorValueChangeCommand([new ColorValueChangeCommand.ColorValueChangeInfo(owner, _propertyIdentifier, beforeValue.Clone(), value.Clone())]);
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
