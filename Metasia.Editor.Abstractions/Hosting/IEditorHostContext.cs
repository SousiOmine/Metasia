using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Logging;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Abstractions.Types;

namespace Metasia.Editor.Abstractions.Hosting;

/// <summary>
/// プラグインに渡すホストのサービス群。
/// 各サービスのスレッド要件に従うこと。プラグインの初期化はUIスレッド以外のスレッドで実行される。
/// UIスレッドでの利用が明記されているサービスは、プラグイン自身がUIスレッドへディスパッチしてから呼ぶこと。
/// </summary>
public interface IEditorHostContext
{
    ISelectionState SelectionState { get; }

    ITimelineViewStateStore TimelineViewStateStore { get; }

    IPlaybackState PlaybackState { get; }

    INotificationService NotificationService { get; }

    IPluginLogger Logger { get; }

    IProjectService ProjectService { get; }

    IProjectLifecycleService ProjectLifecycleService { get; }

    IEditingService EditingService { get; }

    ITimelineService TimelineService { get; }

    IPropertyService PropertyService { get; }

    ITypeCatalog TypeCatalog { get; }

    IRenderService RenderService { get; }
}
