using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Templates;
using Metasia.Core.Xml;
using Metasia.Editor.Models.DragDropData;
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

        public Task<DropOperation?> HandleDropAsync(IDataTransfer data, DropTargetContext context)
        {
            var files = data.TryGetFiles();
            if (files == null || !files.Any()) return Task.FromResult<DropOperation?>(null);

            var file = files.First() as IStorageFile;
            if (file == null) return Task.FromResult<DropOperation?>(null);

            var ext = Path.GetExtension(file.Name)?.ToLowerInvariant();
            if (ext != ".mtmp") return Task.FromResult<DropOperation?>(null);

            string filePath = file.Path.LocalPath;
            if (!File.Exists(filePath)) return Task.FromResult<DropOperation?>(null);

            ClipTemplate template;
            try
            {
                template = ClipTemplateSerializer.LoadFromFile(filePath);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "クリップテンプレートを読み込めませんでした: {FilePath}", filePath);
                return Task.FromResult<DropOperation?>(null);
            }

            int baseLayerIndex = context.Timeline.Layers.IndexOf(context.TargetLayer);
            if (baseLayerIndex < 0) baseLayerIndex = 0;

            var clipsToAdd = ClipTemplateSerializer.InstantiateClips(
                template,
                context.TargetFrame,
                baseLayerIndex,
                context.Timeline
            );

            return Task.FromResult<DropOperation?>(new DropOperation("クリップテンプレートから追加", session =>
            {
                foreach (var (clip, layerIndex) in clipsToAdd)
                {
                    while (context.Timeline.Layers.Count <= layerIndex)
                    {
                        var newLayer = new LayerObject
                        {
                            Id = Guid.NewGuid().ToString(),
                            Name = $"Layer {context.Timeline.Layers.Count + 1}"
                        };
                        session.AddLayer(context.Timeline, newLayer);
                    }
                    session.AddClip(context.Timeline.Layers[layerIndex], clip);
                }
            }));
        }
    }
}
