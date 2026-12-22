using System;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.ViewModels.Dialogs;

namespace Metasia.Editor.ViewModels;

public class NewObjectSelectViewModelFactory : INewObjectSelectViewModelFactory
{
    private readonly ITypeCatalog _typeCatalog;

    public NewObjectSelectViewModelFactory(ITypeCatalog typeCatalog)
    {
        _typeCatalog = typeCatalog ?? throw new ArgumentNullException(nameof(typeCatalog));
    }

    public NewObjectSelectViewModel Create(params NewObjectSelectViewModel.TargetType[] targetTypes)
    {
        return new NewObjectSelectViewModel(_typeCatalog, targetTypes);
    }
}
