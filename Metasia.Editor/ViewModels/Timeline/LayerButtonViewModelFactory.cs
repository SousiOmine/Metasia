using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Timeline;

public class LayerButtonViewModelFactory : ILayerButtonViewModelFactory
{
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly ISelectionState _selectionState;
    public LayerButtonViewModelFactory(IEditingService editingService, IProjectState projectState, ISelectionState selectionState)
    {
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(selectionState);
        _editingService = editingService;
        _projectState = projectState;
        _selectionState = selectionState;
    }
    public LayerButtonViewModel Create(LayerObject targetLayerObject)
    {
        ArgumentNullException.ThrowIfNull(_editingService);
        ArgumentNullException.ThrowIfNull(_projectState);
        ArgumentNullException.ThrowIfNull(_selectionState);
        ArgumentNullException.ThrowIfNull(targetLayerObject);
        return new LayerButtonViewModel(targetLayerObject, _editingService, _projectState, _selectionState);
    }
}
