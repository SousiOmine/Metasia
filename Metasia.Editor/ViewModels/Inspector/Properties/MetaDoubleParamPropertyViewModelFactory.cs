using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaDoubleParamPropertyViewModelFactory : IMetaDoubleParamPropertyViewModelFactory
{
    private readonly ISelectionState _selectionState;
    private readonly IEditCommandManager _editCommandManager;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;

    public MetaDoubleParamPropertyViewModelFactory(
        ISelectionState selectionState,
        IEditCommandManager editCommandManager,
        IEditingService editingService,
        IProjectState projectState)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(projectState);
        _selectionState = selectionState;
        _editCommandManager = editCommandManager;
        _editingService = editingService;
        _projectState = projectState;
    }

    public MetaDoubleParamPropertyViewModel Create(string propertyIdentifier, MetaDoubleParam target, double min = double.MinValue, double max = double.MaxValue, double recommendMin = double.MinValue, double recommendMax = double.MaxValue, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        return new MetaDoubleParamPropertyViewModel(
            _selectionState,
            propertyIdentifier,
            _editCommandManager,
            _editingService,
            _projectState,
            target,
            min,
            max,
            recommendMin,
            recommendMax,
            allowMultiClipApply,
            owner);
    }
}