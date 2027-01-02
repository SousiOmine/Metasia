using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector;

public class ClipSettingPaneViewModel : ViewModelBase
{
    public ClipObject? TargetObject
    {
        get => _targetObject;
        set
        {
            if (_disposed || _targetObject == value) return;
            _targetObject = value;
            TargetObjectChanged?.Invoke(this, EventArgs.Empty);
            this.RaisePropertyChanged(nameof(IsAudible));
            buildSettingUI();
        }
    }

    public bool IsActiveCheck
    {
        get => _isActiveCheck;
        set => this.RaiseAndSetIfChanged(ref _isActiveCheck, value);
    }

    public bool IsAudible
    {
        get
        {
            if (TargetObject is null) return false;
            return TargetObject is IAudible;
        }
    }

    public ObservableCollection<PropertyRouterViewModel> Properties { get; set; } = new();

    public AudioEffectsViewModel AudioEffectsVm
    {
        get => _audioEffectsViewModel;
        set => this.RaiseAndSetIfChanged(ref _audioEffectsViewModel, value);
    }

    public VisualEffectsViewModel VisualEffectsVm
    {
        get => _visualEffectsViewModel;
        set => this.RaiseAndSetIfChanged(ref _visualEffectsViewModel, value);
    }

    public ICommand IsActiveCheckCommand { get; set; }

    public event EventHandler? TargetObjectChanged;

    private ClipObject? _targetObject;
    private AudioEffectsViewModel _audioEffectsViewModel;
    private VisualEffectsViewModel _visualEffectsViewModel;
    private bool _isActiveCheck;
    private readonly IPropertyRouterViewModelFactory _propertyRouterViewModelFactory;
    private readonly IAudioEffectsViewModelFactory _audioEffectsViewModelFactory;
    private readonly IVisualEffectsViewModelFactory _visualEffectsViewModelFactory;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private bool _disposed;
    public ClipSettingPaneViewModel(
        IPropertyRouterViewModelFactory propertyRouterViewModelFactory,
        IAudioEffectsViewModelFactory audioEffectsViewModelFactory,
        IVisualEffectsViewModelFactory visualEffectsViewModelFactory,
        IEditingService editingService,
        IProjectState projectState)
    {
        ArgumentNullException.ThrowIfNull(propertyRouterViewModelFactory);
        ArgumentNullException.ThrowIfNull(audioEffectsViewModelFactory);
        ArgumentNullException.ThrowIfNull(visualEffectsViewModelFactory);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        IsActiveCheckCommand = ReactiveCommand.Create(() => { isActiveCheck_Click(); });
        _propertyRouterViewModelFactory = propertyRouterViewModelFactory;
        _audioEffectsViewModelFactory = audioEffectsViewModelFactory;
        _visualEffectsViewModelFactory = visualEffectsViewModelFactory;
        _editingService = editingService;
        _projectState = projectState;
    }

    private void buildSettingUI()
    {
        ClearSettingUI();
        if (TargetObject is null || _disposed) return;

        IsActiveCheck = TargetObject.IsActive;

        var editableProperties = ObjectPropertyFinder.FindEditableProperties(TargetObject);

        foreach (var property in editableProperties)
        {
            Properties.Add(_propertyRouterViewModelFactory.Create(property, allowMultiClipApply: true));
        }

        if (TargetObject is IAudible audible)
        {
            AudioEffectsVm = _audioEffectsViewModelFactory.Create(audible);
        }

        if (TargetObject is IRenderable renderable)
        {
            VisualEffectsVm = _visualEffectsViewModelFactory.Create(renderable);
        }
    }

    private void ClearSettingUI()
    {
        var properties = Properties.ToArray();
        Properties.Clear();
        foreach (var property in properties)
        {
            property.Dispose();
        }

        if (AudioEffectsVm is { } audioEffects)
        {
            AudioEffectsVm = null!;
            audioEffects.Dispose();
        }
        if (VisualEffectsVm is { } visualEffects)
        {
            VisualEffectsVm = null!;
            visualEffects.Dispose();
        }
    }

    private void isActiveCheck_Click()
    {
        if (TargetObject is null) return;

        var timeline = _projectState.CurrentTimeline;
        if (timeline is null || !timeline.Layers.Any(layer => layer.Objects.Contains(TargetObject)))
        {
            return;
        }

        _editingService.Edit("クリップの有効状態を変更", session => session.SetClipsActive([TargetObject], IsActiveCheck));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _targetObject = null;
            this.RaisePropertyChanged(nameof(TargetObject));
            TargetObjectChanged?.Invoke(this, EventArgs.Empty);
            ClearSettingUI();
        }

        base.Dispose(disposing);
    }
}
