using Metasia.Core.Objects.Clips;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Models.Timeline.Preview;

/// <summary>
/// クリップ種別に応じたプレビューを生成する。
/// </summary>
public interface IClipPreviewProvider
{
    bool CanHandle(ClipObject clip);

    IClipPreviewViewModel? Create(ClipObject clip, ClipPreviewContext context);
}

public sealed class ClipPreviewContext
{
    public ClipPreviewContext(IProjectState projectState)
    {
        ProjectState = projectState ?? throw new System.ArgumentNullException(nameof(projectState));
    }

    public IProjectState ProjectState { get; }
}
