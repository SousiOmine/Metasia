using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaFontParamPropertyViewModelFactory : IMetaFontParamPropertyViewModelFactory
{
    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly IFontCatalogService _fontCatalogService;

    public MetaFontParamPropertyViewModelFactory(
        ISelectionState selectionState,
        IEditingService editingService,
        IProjectState projectState,
        IFontCatalogService fontCatalogService)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(fontCatalogService);

        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _fontCatalogService = fontCatalogService;
    }

    public MetaFontParamPropertyViewModel Create(string propertyIdentifier, MetaFontParam target, bool allowMultiClipApply = true, IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(propertyIdentifier);
        ArgumentNullException.ThrowIfNull(target);
        var fonts = _fontCatalogService.GetInstalledFonts();
        return new MetaFontParamPropertyViewModel(
            _selectionState,
            _editingService,
            _projectState,
            propertyIdentifier,
            target,
            fonts,
            _fontCatalogService,
            allowMultiClipApply,
            owner);
    }
}
