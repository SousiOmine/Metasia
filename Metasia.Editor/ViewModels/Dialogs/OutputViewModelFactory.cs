using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Services.PluginService;
using Metasia.Core.Render;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.ViewModels.Dialogs;

public class OutputViewModelFactory : IOutputViewModelFactory
{
    private readonly IProjectState _projectState;
    private readonly IFileDialogService _fileDialogService;
    private readonly MediaOutputRegistry _mediaOutputRegistry;
    private readonly IEncodeService _encodeService;
    private readonly INotificationService _notificationService;
    private readonly MediaAccessorRouter _mediaAccessorRouter;
    private readonly IRenderSurfaceFactory _renderSurfaceFactory;
    private readonly ILogger<OutputViewModel> _logger;

    public OutputViewModelFactory(
        IProjectState projectState,
        MediaAccessorRouter mediaAccessorRouter,
        IFileDialogService fileDialogService,
        MediaOutputRegistry mediaOutputRegistry,
        IEncodeService encodeService,
        INotificationService notificationService,
        IRenderSurfaceFactory renderSurfaceFactory,
        ILogger<OutputViewModel>? logger = null)
    {
        _projectState = projectState;
        _mediaAccessorRouter = mediaAccessorRouter;
        _fileDialogService = fileDialogService;
        _mediaOutputRegistry = mediaOutputRegistry;
        _encodeService = encodeService;
        _notificationService = notificationService;
        _renderSurfaceFactory = renderSurfaceFactory;
        _logger = logger ?? NullLogger<OutputViewModel>.Instance;
    }
    public OutputViewModel Create()
    {
        return new OutputViewModel(_projectState, _mediaAccessorRouter, _fileDialogService, _mediaOutputRegistry, _encodeService, _notificationService, _renderSurfaceFactory, _logger);
    }
}
