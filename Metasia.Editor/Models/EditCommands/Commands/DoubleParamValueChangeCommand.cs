using System;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.EditCommands;

namespace Metasia.Editor.Models.EditCommands.Commands;

/// <summary>
/// MetaDoubleParamの値をインスタンス直接指定で変更するコマンド
/// </summary>
public class DoubleParamValueChangeCommand : IEditCommand
{
    public string Description => "数値パラメータの変更";

    private readonly MetaDoubleParam _target;
    private readonly double _beforeValue;
    private readonly double _afterValue;

    public DoubleParamValueChangeCommand(MetaDoubleParam target, double value)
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
