using System;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.EditCommands;

namespace Metasia.Editor.Models.EditCommands.Commands;

/// <summary>
/// MetaIntParamの値をインスタンス直接指定で変更するコマンド
/// </summary>
public class IntParamValueChangeCommand : IEditCommand
{
    public string Description => "整数パラメータの変更";

    private readonly MetaIntParam _target;
    private readonly int _beforeValue;
    private readonly int _afterValue;

    public IntParamValueChangeCommand(MetaIntParam target, int value)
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
