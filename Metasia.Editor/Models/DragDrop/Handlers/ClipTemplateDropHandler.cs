using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Templates;
using Metasia.Core.Xml;
using Metasia.Editor.Models.DragDropData;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.EditCommands.Commands;

namespace Metasia.Editor.Models.DragDrop.Handlers
{
    public class ClipTemplateDropHandler : IDropHandler
    {
        private readonly ILogger<ClipTemplateDropHandler> _logger;

        public ClipTemplateDropHandler(ILogger<ClipTemplateDropHandler>? logger = null)
        {
            _logger = logger ?? NullLogger<ClipTemplateDropHandler>.Instance;
        }

        public int Priority => 5;

        public bool CanHandle(IDataTransfer data, DropTargetContext context)
        {
            var files = data.TryGetFiles();
            if (files == null || !files.Any()) return false;

            var file = files.First() as IStorageFile;
            if (file == null) return false;

            var ext = Path.GetExtension(file.Name)?.ToLowerInvariant();
            return ext == ".mtmp";
        }

        public DropPreviewResult HandleDragOver(IDataTransfer data, DropTargetContext context)
        {
            if (!CanHandle(data, context))
            {
                return DropPreviewResult.None;
            }

            return DropPreviewResult.Copy(null);
        }

        public Task<IEditCommand?> HandleDropAsync(IDataTransfer data, DropTargetContext context)
        {
            var files = data.TryGetFiles();
            if (files == null || !files.Any()) return Task.FromResult<IEditCommand?>(null);

            var file = files.First() as IStorageFile;
            if (file == null) return Task.FromResult<IEditCommand?>(null);

            var ext = Path.GetExtension(file.Name)?.ToLowerInvariant();
            if (ext != ".mtmp") return Task.FromResult<IEditCommand?>(null);

            string filePath = file.Path.LocalPath;
            if (!File.Exists(filePath)) return Task.FromResult<IEditCommand?>(null);

            ClipTemplate template;
            try
            {
                template = ClipTemplateSerializer.LoadFromFile(filePath);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "クリップテンプレートを読み込めませんでした: {FilePath}", filePath);
                return Task.FromResult<IEditCommand?>(null);
            }

            int baseLayerIndex = context.Timeline.Layers.IndexOf(context.TargetLayer);
            if (baseLayerIndex < 0) baseLayerIndex = 0;

            var clipsToAdd = ClipTemplateSerializer.InstantiateClips(
                template,
                context.TargetFrame,
                baseLayerIndex,
                context.Timeline
            );

            return Task.FromResult<IEditCommand?>(new AddClipsFromTemplateCommand(context.Timeline, clipsToAdd));
        }
    }
}