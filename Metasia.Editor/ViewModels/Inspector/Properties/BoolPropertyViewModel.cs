using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class BoolPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public bool PropertyValue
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

            UpdateBoolValue(previous, value);
        }
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    private string _propertyDisplayName = string.Empty;
    private bool _propertyValue;
    private string _propertyIdentifier = string.Empty;
    private ISelectionState _selectionState;
    private IEditingService _editingService;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;

    public BoolPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        bool target,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _propertyValue = target;
        _propertyIdentifier = propertyIdentifier;
        _selectionState = selectionState;
        _editingService = editingService;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
    }

    private void UpdateBoolValue(bool beforeValue, bool afterValue)
    {
        var owners = GetTargetOwners().ToList();
        if (owners.Count == 0)
        {
            return;
        }

        _editingService.Edit("真偽値プロパティを変更", session =>
        {
            foreach (var owner in owners)
            {
                session.SetBool(owner, _propertyIdentifier, afterValue);
            }
        });
    }

    private IEnumerable<IMetasiaObject> GetTargetOwners()
    {
        if (_allowMultiClipApply)
        {
            foreach (var clip in _selectionState.SelectedClips)
            {
                var target = TimelineInteractor.FindEditablePropertyTargetInClip(clip, _propertyIdentifier, typeof(bool));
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

        var single = TimelineInteractor.FindEditablePropertyTarget(owner, _propertyIdentifier, typeof(bool));
        if (single is not null)
        {
            yield return single.Owner;
        }
    }
}