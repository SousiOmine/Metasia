using System;
using Metasia.Core.Objects;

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
        if (!_timeline.ContainsLayer(_layer))
        {
            _timeline.AddLayer(_layer);
        }
    }

    public void Undo()
    {
        if (_timeline.ContainsLayer(_layer))
        {
            _timeline.RemoveLayer(_layer);
        }
    }
}
