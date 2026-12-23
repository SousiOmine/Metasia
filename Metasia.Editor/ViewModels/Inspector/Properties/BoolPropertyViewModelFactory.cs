using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using System;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class BoolPropertyViewModelFactory : IBoolPropertyViewModelFactory
{
    private readonly ISelectionState selectionState;
    private readonly IEditingService editingService;

    public BoolPropertyViewModelFactory(ISelectionState selectionState, IEditingService editingService)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editingService);
        this.selectionState = selectionState;
        this.editingService = editingService;
    }

    public BoolPropertyViewModel Create(string propertyIdentifier, bool target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(propertyIdentifier);
        return new BoolPropertyViewModel(selectionState, propertyIdentifier, editingService, target, allowMultiClipApply, owner);
    }
}
