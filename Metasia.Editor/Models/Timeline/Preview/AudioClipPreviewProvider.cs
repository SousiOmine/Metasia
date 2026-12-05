using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Editor.Services.Audio;
using Metasia.Editor.ViewModels.Timeline;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.Models.Timeline.Preview;

public sealed class AudioClipPreviewProvider : IClipPreviewProvider
{
    private readonly IAudioWaveformService _waveformService;
    private readonly ILogger<AudioWaveformPreviewViewModel> _logger;

    public AudioClipPreviewProvider(
        IAudioWaveformService waveformService,
        ILogger<AudioWaveformPreviewViewModel>? logger = null)
    {
        _waveformService = waveformService ?? throw new System.ArgumentNullException(nameof(waveformService));
        _logger = logger ?? NullLogger<AudioWaveformPreviewViewModel>.Instance;
    }

    public bool CanHandle(ClipObject clip)
    {
        return clip is AudioObject;
    }

    public IClipPreviewViewModel? Create(ClipObject clip, ClipPreviewContext context)
    {
        if (clip is not AudioObject audioObject)
        {
            return null;
        }

        return new AudioWaveformPreviewViewModel(audioObject, _waveformService, context.ProjectState, _logger);
    }
}
