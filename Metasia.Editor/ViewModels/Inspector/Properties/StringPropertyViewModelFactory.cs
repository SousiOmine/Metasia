using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class StringPropertyViewModelFactory : IStringPropertyViewModelFactory
{
    private readonly ISelectionState selectionState;
    private readonly IEditCommandManager editCommandManager;
    private readonly IEditingService editingService;
    private readonly IProjectState projectState;

    public StringPropertyViewModelFactory(ISelectionState selectionState, IEditCommandManager editCommandManager, IEditingService editingService, IProjectState projectState)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        this.selectionState = selectionState;
        this.editCommandManager = editCommandManager;
        this.editingService = editingService;
        this.projectState = projectState;
    }

    public StringPropertyViewModel Create(string propertyIdentifier, string target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(propertyIdentifier);
        ArgumentNullException.ThrowIfNull(target);
        return new StringPropertyViewModel(selectionState, propertyIdentifier, editCommandManager, editingService, projectState, target, allowMultiClipApply, owner);
    }
}