using System;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.EditCommands;

namespace Metasia.Editor.Models.EditCommands.Commands;

/// <summary>
/// BlendModeParamの値をインスタンス直接指定で変更するコマンド
/// </summary>
public class BlendModeParamValueChangeCommand : IEditCommand
{
    public string Description => "合成モードの変更";

    private readonly BlendModeParam _target;
    private readonly BlendModeKind _beforeValue;
    private readonly BlendModeKind _afterValue;

    public BlendModeParamValueChangeCommand(BlendModeParam target, BlendModeKind value)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _beforeValue = target.Value;
        _afterValue = value;
    }

    public void Execute()
    {
        _target.Value = _afterValue;
    }

    public void Undo()
    {
        _target.Value = _beforeValue;
    }
}
