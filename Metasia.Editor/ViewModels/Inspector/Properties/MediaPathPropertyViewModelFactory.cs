using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MediaPathPropertyViewModelFactory : IMediaPathPropertyViewModelFactory
{
    private readonly IEditingService _editingService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IProjectState _projectState;
    private readonly ISettingsService _settingsService;
    private readonly ProjectUiWorkflow _projectUiWorkflow;

    public MediaPathPropertyViewModelFactory(
        IEditingService editingService,
        IFileDialogService fileDialogService,
        IProjectState projectState,
        ISettingsService settingsService,
        ProjectUiWorkflow projectUiWorkflow)
    {
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(fileDialogService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(settingsService);
        ArgumentNullException.ThrowIfNull(projectUiWorkflow);
        _editingService = editingService;
        _fileDialogService = fileDialogService;
        _projectState = projectState;
        _settingsService = settingsService;
        _projectUiWorkflow = projectUiWorkflow;
    }

    public MediaPathPropertyViewModel Create(string propertyIdentifier, MediaPath target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new MediaPathPropertyViewModel(propertyIdentifier, target, _editingService, _fileDialogService, _projectState, _settingsService, _projectUiWorkflow, allowMultiClipApply, owner);
    }
}
