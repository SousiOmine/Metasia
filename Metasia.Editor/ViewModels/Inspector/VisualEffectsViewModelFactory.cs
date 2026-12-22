using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector;

public class VisualEffectsViewModelFactory : IVisualEffectsViewModelFactory
{
    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;
    private readonly IPropertyRouterViewModelFactory _propertyRouterViewModelFactory;
    private readonly INewObjectSelectViewModelFactory _newObjectSelectViewModelFactory;

    public VisualEffectsViewModelFactory(
        IProjectState projectState,
        IEditingService editingService,
        IPropertyRouterViewModelFactory propertyRouterViewModelFactory,
        INewObjectSelectViewModelFactory newObjectSelectViewModelFactory)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        _projectState = projectState;
        _editingService = editingService;
        _propertyRouterViewModelFactory = propertyRouterViewModelFactory;
        _newObjectSelectViewModelFactory = newObjectSelectViewModelFactory;
    }

    public VisualEffectsViewModel Create(IRenderable target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new VisualEffectsViewModel(target, _projectState, _editingService, _propertyRouterViewModelFactory, _newObjectSelectViewModelFactory);
    }
}
