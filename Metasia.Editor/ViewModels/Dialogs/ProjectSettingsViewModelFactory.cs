using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.ViewModels.Dialogs;

public class ProjectSettingsViewModelFactory : IProjectSettingsViewModelFactory
{
    private readonly IProjectState _projectState;
    private readonly IPlaybackState _playbackState;
    private readonly INotificationService _notificationService;

    public ProjectSettingsViewModelFactory(
        IProjectState projectState,
        IPlaybackState playbackState,
        INotificationService notificationService)
    {
        _projectState = projectState;
        _playbackState = playbackState;
        _notificationService = notificationService;
    }

    public ProjectSettingsViewModel Create()
    {
        return new ProjectSettingsViewModel(_projectState, _playbackState, _notificationService);
    }
}
