using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;

namespace Metasia.Editor.ViewModels.Inspector;

public class ClipSettingPaneViewModelFactory : IClipSettingPaneViewModelFactory
{
    private readonly IPropertyRouterViewModelFactory _propertyRouterViewModelFactory;
    private readonly IAudioEffectsViewModelFactory _audioEffectsViewModelFactory;
    private readonly IVisualEffectsViewModelFactory _visualEffectsViewModelFactory;
    private readonly IEditingService _editingService;
    public ClipSettingPaneViewModelFactory(
        IPropertyRouterViewModelFactory propertyRouterViewModelFactory,
        IAudioEffectsViewModelFactory audioEffectsViewModelFactory,
        IVisualEffectsViewModelFactory visualEffectsViewModelFactory,
        IEditingService editingService)
    {
        ArgumentNullException.ThrowIfNull(propertyRouterViewModelFactory);
        ArgumentNullException.ThrowIfNull(audioEffectsViewModelFactory);
        ArgumentNullException.ThrowIfNull(visualEffectsViewModelFactory);
        ArgumentNullException.ThrowIfNull(editingService);
        _propertyRouterViewModelFactory = propertyRouterViewModelFactory;
        _audioEffectsViewModelFactory = audioEffectsViewModelFactory;
        _visualEffectsViewModelFactory = visualEffectsViewModelFactory;
        _editingService = editingService;
    }

    public ClipSettingPaneViewModel Create()
    {
        return new ClipSettingPaneViewModel(_propertyRouterViewModelFactory, _audioEffectsViewModelFactory, _visualEffectsViewModelFactory, _editingService);
    }
}