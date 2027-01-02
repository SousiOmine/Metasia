using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using Metasia.Core.Objects;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Render;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.ViewModels.Dialogs;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector;

public class VisualEffectsViewModel : ViewModelBase
{
    public ObservableCollection<VisualEffectItemViewModel> VisualEffectItems { get; } = new();

    public VisualEffectItemViewModel? SelectedVisualEffectItem
    {
        get => _selectedVisualEffectItem;
        set
        {
            if (_selectedVisualEffectItem == value) return;
            this.RaiseAndSetIfChanged(ref _selectedVisualEffectItem, value);
            LoadProperties();
        }
    }

    public ObservableCollection<PropertyRouterViewModel> Properties { get; set; } = new();

    public ICommand NewEffectCommand { get; init; }
    public ICommand DeleteEffectCommand { get; init; }
    public Interaction<NewObjectSelectViewModel, IMetasiaObject?> NewObjectSelectInteraction { get; } = new();

    private VisualEffectItemViewModel? _selectedVisualEffectItem;
    private readonly IRenderable _target;
    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;
    private readonly IPropertyRouterViewModelFactory _propertyRouterViewModelFactory;
    private readonly INewObjectSelectViewModelFactory _newObjectSelectViewModelFactory;

    public VisualEffectsViewModel(
        IRenderable target,
        IProjectState projectState,
        IEditingService editingService,
        IPropertyRouterViewModelFactory propertyRouterViewModelFactory,
        INewObjectSelectViewModelFactory newObjectSelectViewModelFactory)
    {
        _target = target;
        _projectState = projectState;
        _editingService = editingService;
        _propertyRouterViewModelFactory = propertyRouterViewModelFactory;
        _newObjectSelectViewModelFactory = newObjectSelectViewModelFactory;

        NewEffectCommand = ReactiveCommand.CreateFromTask(async () =>
        {
            var selectVm = _newObjectSelectViewModelFactory.Create(NewObjectSelectViewModel.TargetType.VisualEffect);
            var result = await NewObjectSelectInteraction.Handle(selectVm);
            if (result is VisualEffectBase effect)
            {
                _editingService.Edit("視覚エフェクトを追加", session => session.AddVisualEffect(_target, effect));
            }
        });

        DeleteEffectCommand = ReactiveCommand.Create(TryDeleteEffect);

        _projectState.TimelineChanged += LoadEffects;

        LoadEffects();
    }

    private void LoadEffects()
    {
        if (_disposed) return;
        if (_isReloading)
        {
            _reloadPending = true;
            return;
        }
        do
        {
            _reloadPending = false;
            _isReloading = true;
            try
            {
                LoadEffectsCore();
            }
            finally
            {
                _isReloading = false;
            }
        }
        while (_reloadPending && !_disposed);
    }

    private void DrainPendingReload()
    {
        if (_disposed || !_reloadPending)
        {
            return;
        }

        _reloadPending = false;
        LoadEffects();
    }

    private void LoadEffectsCore()
    {
        var selectedId = SelectedVisualEffectItem is null ? string.Empty : SelectedVisualEffectItem.EffectId;
        _selectedVisualEffectItem = null;
        this.RaisePropertyChanged(nameof(SelectedVisualEffectItem));
        DisposeEffectItems();

        for (int i = 0; i < _target.VisualEffects.Count; i++)
        {
            var effect = _target.VisualEffects[i];
            VisualEffectItems.Add(new VisualEffectItemViewModel(
                effect,
                canMoveUp: i > 0,
                canMoveDown: i < _target.VisualEffects.Count - 1,
                moveUp: () => TryMoveEffect(effect.Id, -1),
                moveDown: () => TryMoveEffect(effect.Id, 1),
                changeIsActive: isActive => TryChangeEffectIsActive(effect.Id, isActive)));
        }

        var nextSelected = VisualEffectItems.FirstOrDefault(x => x.EffectId == selectedId);
        _selectedVisualEffectItem = nextSelected;
        this.RaisePropertyChanged(nameof(SelectedVisualEffectItem));
        LoadPropertiesCore();
    }

    private void DisposeEffectItems()
    {
        var items = VisualEffectItems.ToArray();
        VisualEffectItems.Clear();
        foreach (var item in items)
        {
            item.Dispose();
        }
    }

    private void DisposeProperties()
    {
        var properties = Properties.ToArray();
        Properties.Clear();
        foreach (var property in properties)
        {
            property.Dispose();
        }
    }

    private void LoadProperties()
    {
        if (_disposed) return;
        if (_isReloading)
        {
            _reloadPending = true;
            return;
        }
        _isReloading = true;
        try
        {
            LoadPropertiesCore();
        }
        finally
        {
            _isReloading = false;
        }
        DrainPendingReload();
    }

    private void LoadPropertiesCore()
    {
        DisposeProperties();
        var selectedEffect = _target.VisualEffects.FirstOrDefault(x => x.Id == SelectedVisualEffectItem?.EffectId);
        if (selectedEffect is null) return;

        var editableProperties = ObjectPropertyFinder.FindEditableProperties(selectedEffect);
        foreach (var property in editableProperties)
        {
            Properties.Add(_propertyRouterViewModelFactory.Create(property, allowMultiClipApply: false));
        }
    }

    private void TryDeleteEffect()
    {
        if (SelectedVisualEffectItem is null) return;
        var selectedEffect = _target.VisualEffects.Find(x => x.Id == SelectedVisualEffectItem.EffectId);
        if (selectedEffect is null) return;

        _editingService.Edit("視覚エフェクトを削除", session => session.RemoveVisualEffect(_target, selectedEffect));
    }

    private void TryMoveEffect(string effectId, int delta)
    {
        var effect = _target.VisualEffects.FirstOrDefault(x => x.Id == effectId);
        if (effect is null) return;

        int currentIndex = _target.VisualEffects.IndexOf(effect);
        if (currentIndex == -1) return;

        int newIndex = currentIndex + delta;
        if (newIndex < 0 || newIndex >= _target.VisualEffects.Count) return;

        _editingService.Edit("視覚エフェクトを移動", session => session.MoveVisualEffect(_target, effect, newIndex));
    }

    private void TryChangeEffectIsActive(string effectId, bool isActive)
    {
        var effect = _target.VisualEffects.FirstOrDefault(x => x.Id == effectId);
        if (effect is null || effect.IsActive == isActive) return;

        _editingService.Edit("視覚エフェクトの有効状態を変更", session => session.SetVisualEffectActive(_target, effect, isActive));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= LoadEffects;
            DisposeProperties();
            DisposeEffectItems();
            _selectedVisualEffectItem = null;
            this.RaisePropertyChanged(nameof(SelectedVisualEffectItem));
        }

        base.Dispose(disposing);
    }

    private bool _disposed;
    private bool _isReloading;
    private bool _reloadPending;
}

public sealed class VisualEffectItemViewModel : ViewModelBase
{
    public string EffectId { get; init; } = string.Empty;
    public string EffectName { get; init; } = string.Empty;
    public bool CanMoveUp { get; }
    public bool CanMoveDown { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            this.RaiseAndSetIfChanged(ref _isActive, value);
            _changeIsActive(value);
        }
    }

    private readonly Action<bool> _changeIsActive;
    private bool _isActive;

    public VisualEffectItemViewModel(
        IVisualEffect effect,
        bool canMoveUp,
        bool canMoveDown,
        Action moveUp,
        Action moveDown,
        Action<bool> changeIsActive)
    {
        EffectId = effect.Id;
        EffectName = DisplayTextResolver.ResolveVisualEffectDisplayName(effect.GetType());
        CanMoveUp = canMoveUp;
        CanMoveDown = canMoveDown;
        _isActive = effect.IsActive;
        _changeIsActive = changeIsActive ?? throw new ArgumentNullException(nameof(changeIsActive));
        MoveUpCommand = ReactiveCommand.Create(() => moveUp());
        MoveDownCommand = ReactiveCommand.Create(() => moveDown());
    }
}
