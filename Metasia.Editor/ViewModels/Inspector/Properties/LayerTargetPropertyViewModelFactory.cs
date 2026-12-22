using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class LayerTargetPropertyViewModelFactory : ILayerTargetPropertyViewModelFactory
{
    private readonly ISelectionState _selectionState;
    private readonly IEditCommandManager _editCommandManager;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;

    public LayerTargetPropertyViewModelFactory(
        ISelectionState selectionState,
        IEditCommandManager editCommandManager,
        IEditingService editingService,
        IProjectState projectState)
    {
        _selectionState = selectionState;
        _editCommandManager = editCommandManager;
        _editingService = editingService;
        _projectState = projectState;
    }

    public LayerTargetPropertyViewModel Create(string propertyIdentifier, LayerTarget target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        return new LayerTargetPropertyViewModel(
            _selectionState,
            propertyIdentifier,
            _editCommandManager,
            _editingService,
            _projectState,
            target,
            allowMultiClipApply,
            owner);
    }
}
