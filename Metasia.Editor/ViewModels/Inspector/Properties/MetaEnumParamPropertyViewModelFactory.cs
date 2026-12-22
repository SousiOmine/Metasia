using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaEnumParamPropertyViewModelFactory : IMetaEnumParamPropertyViewModelFactory
{
    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;

    public MetaEnumParamPropertyViewModelFactory(
        ISelectionState selectionState,
        IEditingService editingService,
        IProjectState projectState)
    {
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
    }

    public MetaEnumParamPropertyViewModel Create(string propertyIdentifier, MetaEnumParam target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        return new MetaEnumParamPropertyViewModel(
            _selectionState,
            propertyIdentifier,
            _editingService,
            _projectState,
            target,
            allowMultiClipApply,
            owner);
    }
}
