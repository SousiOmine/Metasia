using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class BlendModeParamPropertyViewModelFactory : IBlendModeParamPropertyViewModelFactory
{
    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;

    public BlendModeParamPropertyViewModelFactory(
        ISelectionState selectionState,
        IEditingService editingService,
        IProjectState projectState)
    {
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
    }

    public BlendModeParamPropertyViewModel Create(string propertyIdentifier, BlendModeParam target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        return new BlendModeParamPropertyViewModel(
            _selectionState,
            propertyIdentifier,
            _editingService,
            _projectState,
            target,
            allowMultiClipApply,
            owner);
    }
}
