using Metasia.Core.Coordinate;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.States;
using System;

namespace Metasia.Editor.ViewModels.Inspector.Properties.Components;

public class InterpolationLogicMenuItemViewModelFactory : IInterpolationLogicMenuItemViewModelFactory
{
    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;

    public InterpolationLogicMenuItemViewModelFactory(
        IProjectState projectState,
        IEditingService editingService)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(editingService);
        _projectState = projectState;
        _editingService = editingService;
    }

    public InterpolationLogicMenuItemViewModel Create(MetaNumberParam<double> param, CoordPoint coordPoint, Type interpolationLogicType)
    {
        ArgumentNullException.ThrowIfNull(coordPoint);
        ArgumentNullException.ThrowIfNull(interpolationLogicType);
        return new InterpolationLogicMenuItemViewModel(param, coordPoint, interpolationLogicType, _projectState, _editingService);
    }
}
