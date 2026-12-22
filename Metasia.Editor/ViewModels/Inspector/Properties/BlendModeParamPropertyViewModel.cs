using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class BlendModeParamPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public ObservableCollection<string> Options { get; } = new();

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var oldValue = _selectedIndex;
            this.RaiseAndSetIfChanged(ref _selectedIndex, value);
            if (oldValue != value && _propertyValue is not null)
            {
                UpdateSelectedIndex(oldValue, value);
            }
        }
    }

    public BlendModeParam? PropertyValue
    {
        get => _propertyValue;
        set => this.RaiseAndSetIfChanged(ref _propertyValue, value);
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    private string _propertyDisplayName = string.Empty;
    private int _selectedIndex = 0;
    private string _propertyIdentifier = string.Empty;
    private BlendModeParam? _propertyValue;
    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;
    private bool _optionsInitialized = false;
    private bool _disposed = false;

    public BlendModeParamPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        BlendModeParam target,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _propertyIdentifier = propertyIdentifier;
        _propertyValue = target;
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _projectState.TimelineChanged += OnTimelineChanged;

        InitializeOptions();
        UpdateSelectedIndexFromValue();
    }

    private void InitializeOptions()
    {
        if (!_optionsInitialized)
        {
            Options.Clear();
            foreach (var option in BlendModeParam.AllOptions)
            {
                Options.Add(option.ToString());
            }
            _optionsInitialized = true;
        }
    }

    private void UpdateSelectedIndex(int oldIndex, int newIndex)
    {
        if (_propertyValue is null || oldIndex == newIndex || newIndex < 0 || newIndex >= BlendModeParam.AllOptions.Count)
        {
            return;
        }

        var newValue = BlendModeParam.AllOptions[newIndex];
        var targets = GetTargetParams().ToList();
        if (targets.Count == 0)
        {
            return;
        }

        _editingService.Edit("合成モードを変更", session =>
        {
            foreach (var target in targets)
            {
                if (target.PropertyValue is BlendModeParam param)
                {
                    session.SetBlendMode(param, newValue);
                }
            }
        });
    }

    private IEnumerable<TimelineInteractor.EditablePropertyTarget> GetTargetParams()
    {
        if (_allowMultiClipApply)
        {
            foreach (var clip in _selectionState.SelectedClips)
            {
                var target = TimelineInteractor.FindEditablePropertyTargetInClip(clip, _propertyIdentifier, typeof(BlendModeParam));
                if (target is not null)
                {
                    yield return target;
                }
            }
            yield break;
        }

        var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (owner is null)
        {
            yield break;
        }

        var single = TimelineInteractor.FindEditablePropertyTarget(owner, _propertyIdentifier, typeof(BlendModeParam));
        if (single is not null)
        {
            yield return single;
        }
    }

    private void UpdateSelectedIndexFromValue()
    {
        if (_propertyValue is not null)
        {
            var newIndex = BlendModeParam.AllOptions.ToList().IndexOf(_propertyValue.Value);
            if (newIndex >= 0)
            {
                _selectedIndex = newIndex;
                this.RaisePropertyChanged(nameof(SelectedIndex));
            }
        }
    }

    private void OnTimelineChanged()
    {
        UpdateSelectedIndexFromValue();
    }

    public new void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected new virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _projectState.TimelineChanged -= OnTimelineChanged;
            }

            _disposed = true;
        }
    }
}