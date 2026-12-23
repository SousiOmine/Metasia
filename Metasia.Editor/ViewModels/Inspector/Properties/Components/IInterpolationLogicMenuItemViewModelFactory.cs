using Metasia.Core.Coordinate;
using Metasia.Core.Objects.Parameters;
using System;

namespace Metasia.Editor.ViewModels.Inspector.Properties.Components;

public interface IInterpolationLogicMenuItemViewModelFactory
{
    InterpolationLogicMenuItemViewModel Create(MetaNumberParam<double> param, CoordPoint coordPoint, Type interpolationLogicType);
}
