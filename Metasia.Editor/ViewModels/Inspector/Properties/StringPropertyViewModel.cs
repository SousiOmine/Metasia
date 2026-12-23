using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Timers;
using Avalonia.Threading;
using Metasia.Core.Objects;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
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

    private Timer? _valueEnterTimer;
    private bool _isValueEnteringFlag = false;
    private string _beforeValue = string.Empty;
    private bool _suppressChangeEvents = false;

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
    }

    private void TryValueEnter(string previousValue)
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isValueEnteringFlag)
        {
            _beforeValue = previousValue;
            _isValueEnteringFlag = true;
        }

        if (PropertyValue == _beforeValue)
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
                if (PropertyValue != _beforeValue)
                {
                    UpdateStringValue(_beforeValue, PropertyValue);
                }

                _isValueEnteringFlag = false;
            });
        };
    }

    private void ValueChanging()
    {
        PreviewUpdateStringValue(_beforeValue, PropertyValue);
    }

    private void UpdateStringValue(string beforeValue, string value)
    {
        ApplyStringValue(value, preview: false);
    }

    private void PreviewUpdateStringValue(string beforeValue, string value)
    {
        ApplyStringValue(value, preview: true);
    }

    private void ApplyStringValue(string value, bool preview)
    {
        var owners = ResolveTargetOwners();
        if (owners.Count == 0)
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
}
