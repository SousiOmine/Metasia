using System;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;

namespace Metasia.Editor.Models.EditCommands.Commands;

/// <summary>
/// タイムラインへレイヤーを追加するコマンド
/// </summary>
public class LayerAddCommand : IEditCommand
{
    public string Description => "レイヤーの追加";

    private readonly TimelineObject _timeline;
    private readonly LayerObject _layer;

    public LayerAddCommand(TimelineObject timeline, LayerObject layer)
    {
        _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        _layer = layer ?? throw new ArgumentNullException(nameof(layer));
    }

    public void Execute()
    {
        if (!_timeline.Layers.Contains(_layer))
        {
            _timeline.Layers.Add(_layer);
        }
    }

    public void Undo()
    {
        if (_timeline.Layers.Contains(_layer))
        {
            _timeline.Layers.Remove(_layer);
        }
    }
}
