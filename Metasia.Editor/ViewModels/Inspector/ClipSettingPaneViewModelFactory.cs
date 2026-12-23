using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.ViewModels.Inspector;

public class ClipSettingPaneViewModelFactory : IClipSettingPaneViewModelFactory
{
    private readonly IPropertyRouterViewModelFactory _propertyRouterViewModelFactory;
    private readonly IAudioEffectsViewModelFactory _audioEffectsViewModelFactory;
    private readonly IVisualEffectsViewModelFactory _visualEffectsViewModelFactory;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    public ClipSettingPaneViewModelFactory(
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
        _propertyRouterViewModelFactory = propertyRouterViewModelFactory;
        _audioEffectsViewModelFactory = audioEffectsViewModelFactory;
        _visualEffectsViewModelFactory = visualEffectsViewModelFactory;
        _editingService = editingService;
        _projectState = projectState;
    }

    public ClipSettingPaneViewModel Create()
    {
        return new ClipSettingPaneViewModel(_propertyRouterViewModelFactory, _audioEffectsViewModelFactory, _visualEffectsViewModelFactory, _editingService, _projectState);
    }
}
