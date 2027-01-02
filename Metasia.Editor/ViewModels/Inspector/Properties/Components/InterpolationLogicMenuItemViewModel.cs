using System;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties.Components;

public class InterpolationLogicMenuItemViewModel : ViewModelBase
{
    public string Header
    {
        get => _header;
        set => this.RaiseAndSetIfChanged(ref _header, value);
    }

    public ICommand Command { get; }
    private string _header = string.Empty;

    private MetaNumberParam<double> _propertyParam;
    private CoordPoint _targetCoordPoint;
    private Type _interpolationLogicType;

    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;

    public InterpolationLogicMenuItemViewModel(
        MetaNumberParam<double> param,
        CoordPoint coordPoint,
        Type interpolationLogicType,
        IProjectState projectState,
        IEditingService editingService
        )
    {
        if (!typeof(InterpolationLogicBase).IsAssignableFrom(interpolationLogicType))
        {
            throw new ArgumentException("interpolationLogicType must implement InterpolationLogicBase");
        }

        _propertyParam = param;
        _targetCoordPoint = coordPoint;
        _interpolationLogicType = interpolationLogicType;
        _projectState = projectState;
        _editingService = editingService;

        Header = GetHeader(interpolationLogicType);

        Command = ReactiveCommand.Create(OnSelected);

        _projectState.TimelineChanged += OnTimelineChanged;

        OnTimelineChanged();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= OnTimelineChanged;
        }
        base.Dispose(disposing);
    }

    private bool _disposed;

    private void OnSelected()
    {
        var logic = (InterpolationLogicBase)Activator.CreateInstance(_interpolationLogicType)!;
        _editingService.Edit("補間ロジックを変更", session => session.SetNumberPointInterpolation(_propertyParam, _targetCoordPoint, logic));
    }

    private void OnTimelineChanged()
    {
        if (_disposed)
        {
            return;
        }

        if (_targetCoordPoint.InterpolationLogic?.GetType() == _interpolationLogicType)
        {
            Header = " ・ " + GetHeader(_interpolationLogicType);
        }
        else
        {
            Header = "   " + GetHeader(_interpolationLogicType);
        }
    }

    private string GetHeader(Type type)
    {
        return type.Name switch
        {
            nameof(LinearLogic) => "線形移動",
            nameof(EaseInLogic) => "EaseIn",
            nameof(EaseOutLogic) => "EaseOut",
            nameof(EaseInOutLogic) => "EaseInOut",
            nameof(EaseInStrongLogic) => "EaseIn(強)",
            nameof(EaseOutStrongLogic) => "EaseOut(強)",
            nameof(EaseInOutStrongLogic) => "EaseInOut(強)",
            nameof(TeleportLogic) => "瞬間移動",
            _ => type.Name
        };
    }
}
