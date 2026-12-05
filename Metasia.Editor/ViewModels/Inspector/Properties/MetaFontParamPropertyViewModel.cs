using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaFontParamPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    public ObservableCollection<FontListItem> AvailableFonts { get; } = new();

    /// <summary>
    /// ComboBoxが選択している項目。項目オブジェクトを保持して選択状態を保つ
    /// </summary>
    public FontListItem? SelectedFontItem
    {
        get => _selectedFontItem;
        set
        {
            if (ReferenceEquals(_selectedFontItem, value))
            {
                return;
            }

            _selectedFontItem = value;
            this.RaisePropertyChanged(nameof(SelectedFontItem));

            if (_isRebuildingFontList || value is null)
            {
                return;
            }

            SelectedFont = value.Name;
        }
    }

    public string SelectedFont
    {
        get => _selectedFont;
        set
        {
            var sanitized = string.IsNullOrWhiteSpace(value) ? MetaFontParam.Default.FamilyName : value;
            if (_selectedFont == sanitized)
            {
                return;
            }
            EnsureFontExists(sanitized);
            this.RaiseAndSetIfChanged(ref _selectedFont, sanitized);
            _selectedFontItem = GetFontItem(sanitized);
            this.RaisePropertyChanged(nameof(SelectedFontItem));

            if (!_suppressChangeEvents)
            {
                _fontCatalogService.RegisterRecentFont(sanitized);
                AddRecentFont(sanitized);
                RebuildAvailableFonts();
            }

            ApplyFontChange();
        }
    }

    public bool IsBold
    {
        get => _isBold;
        set
        {
            if (_isBold == value)
            {
                return;
            }
            this.RaiseAndSetIfChanged(ref _isBold, value);
            ApplyFontChange();
        }
    }

    public bool IsItalic
    {
        get => _isItalic;
        set
        {
            if (_isItalic == value)
            {
                return;
            }
            this.RaiseAndSetIfChanged(ref _isItalic, value);
            ApplyFontChange();
        }
    }

    private string _propertyDisplayName = string.Empty;
    private string _propertyIdentifier = string.Empty;
    private string _selectedFont = MetaFontParam.Default.FamilyName;
    private FontListItem? _selectedFontItem;
    private bool _isBold;
    private bool _isItalic;
    private MetaFontParam _propertyValue;
    private bool _suppressChangeEvents;
    private bool _isRebuildingFontList;

    private readonly List<string> _allFonts = new();
    private readonly List<string> _recentFonts = new();
    private readonly Dictionary<string, FontListItem> _fontItems = new(StringComparer.CurrentCultureIgnoreCase);

    private readonly ISelectionState _selectionState;
    private readonly IEditCommandManager _editCommandManager;
    private readonly IProjectState _projectState;
    private readonly IFontCatalogService _fontCatalogService;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;

    public MetaFontParamPropertyViewModel(
        ISelectionState selectionState,
        IEditCommandManager editCommandManager,
        IProjectState projectState,
        string propertyIdentifier,
        MetaFontParam target,
        IEnumerable<string> installedFonts,
        IFontCatalogService fontCatalogService,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(propertyIdentifier);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(installedFonts);
        ArgumentNullException.ThrowIfNull(fontCatalogService);

        _selectionState = selectionState;
        _editCommandManager = editCommandManager;
        _projectState = projectState;
        _fontCatalogService = fontCatalogService;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _propertyIdentifier = propertyIdentifier;
        _propertyDisplayName = propertyIdentifier;
        _propertyValue = target.Clone();

        _allFonts.AddRange(installedFonts
            .Where(font => !string.IsNullOrWhiteSpace(font))
            .Select(font => font.Trim())
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase));

        _recentFonts.AddRange(fontCatalogService.GetRecentFonts()
            .Where(font => !string.IsNullOrWhiteSpace(font))
            .Select(font => font.Trim())
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Take(FontCatalogService.MaxRecentFonts));

        EnsureFontExists(_propertyValue.FamilyName);
        RebuildAvailableFonts();

        _selectionState.SelectionChanged += OnSelectionChanged;
        _projectState.TimelineChanged += OnTimelineChanged;

        UpdateStateFromParam(_propertyValue);
    }

    private void ApplyFontChange()
    {
        var nextValue = BuildCurrentFontParam();
        if (_suppressChangeEvents)
        {
            _propertyValue = nextValue;
            return;
        }

        if (_propertyValue.Equals(nextValue))
        {
            return;
        }

        var before = _propertyValue.Clone();
        var after = nextValue.Clone();
        if (_allowMultiClipApply)
        {
            var command = TimelineInteractor.CreateFontParamValueChangeCommand(_propertyIdentifier, before, after, _selectionState.SelectedClips);
            if (command is not null)
            {
                _editCommandManager.Execute(command);
            }
        }
        else
        {
            var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
            if (owner is null) return;
            var command = new FontParamValueChangeCommand([new FontParamValueChangeCommand.FontParamValueChangeInfo(owner, _propertyIdentifier, before, after)]);
            _editCommandManager.Execute(command);
        }
        _propertyValue = after;
    }

    private MetaFontParam BuildCurrentFontParam()
    {
        return new MetaFontParam(
            string.IsNullOrWhiteSpace(_selectedFont) ? MetaFontParam.Default.FamilyName : _selectedFont,
            _isBold,
            _isItalic);
    }

    private void EnsureFontExists(string font)
    {
        if (string.IsNullOrWhiteSpace(font))
        {
            return;
        }

        string trimmed = font.Trim();
        if (_allFonts.Any(name => string.Equals(name, trimmed, StringComparison.CurrentCultureIgnoreCase)))
        {
            return;
        }

        var insertIndex = 0;
        while (insertIndex < _allFonts.Count &&
               string.Compare(_allFonts[insertIndex], trimmed, StringComparison.CurrentCultureIgnoreCase) < 0)
        {
            insertIndex++;
        }
        _allFonts.Insert(insertIndex, trimmed);
        RebuildAvailableFonts();
    }

    private void AddRecentFont(string font)
    {
        _recentFonts.RemoveAll(name => string.Equals(name, font, StringComparison.CurrentCultureIgnoreCase));
        _recentFonts.Insert(0, font);

        if (_recentFonts.Count > FontCatalogService.MaxRecentFonts)
        {
            _recentFonts.RemoveRange(FontCatalogService.MaxRecentFonts, _recentFonts.Count - FontCatalogService.MaxRecentFonts);
        }
    }

    /// <summary>
    /// 最近使ったフォントを先頭に、残りを名前順で並べ直す。
    /// コレクションをClearするとComboBoxの選択が外れるため、Moveだけで並べ替える。
    /// </summary>
    private void RebuildAvailableFonts()
    {
        var desired = new List<FontListItem>();
        var added = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);

        foreach (var font in _recentFonts)
        {
            AddFontToDesiredList(font, desired, added);
        }

        foreach (var font in _allFonts)
        {
            AddFontToDesiredList(font, desired, added);
        }

        _isRebuildingFontList = true;
        try
        {
            if (AvailableFonts.Count == 0)
            {
                foreach (var item in desired)
                {
                    AvailableFonts.Add(item);
                }
            }
            else
            {
                for (int targetIndex = 0; targetIndex < desired.Count; targetIndex++)
                {
                    int currentIndex = AvailableFonts.IndexOf(desired[targetIndex]);
                    if (currentIndex < 0)
                    {
                        AvailableFonts.Insert(targetIndex, desired[targetIndex]);
                    }
                    else if (currentIndex != targetIndex)
                    {
                        AvailableFonts.Move(currentIndex, targetIndex);
                    }
                }
            }

            _selectedFontItem = GetFontItem(_selectedFont);
            this.RaisePropertyChanged(nameof(SelectedFontItem));
        }
        finally
        {
            _isRebuildingFontList = false;
        }
    }

    private void AddFontToDesiredList(string font, List<FontListItem> desired, HashSet<string> added)
    {
        if (string.IsNullOrWhiteSpace(font) || !added.Add(font))
        {
            return;
        }

        desired.Add(GetFontItem(font));
    }

    private FontListItem GetFontItem(string font)
    {
        if (!_fontItems.TryGetValue(font, out var item))
        {
            item = new FontListItem(font);
            _fontItems[font] = item;
        }

        return item;
    }

    private void OnSelectionChanged()
    {
        RefreshFromSelection();
    }

    private void OnTimelineChanged()
    {
        RefreshFromSelection();
    }

    private void RefreshFromSelection()
    {
        var clip = _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (clip is null)
        {
            return;
        }

        var properties = ObjectPropertyFinder.FindEditableProperties(clip);
        var property = properties.FirstOrDefault(x => x.Identifier == _propertyIdentifier && x.Type == typeof(MetaFontParam));
        if (property?.PropertyValue is MetaFontParam fontParam)
        {
            UpdateStateFromParam(fontParam);
        }
    }

    private void UpdateStateFromParam(MetaFontParam param)
    {
        _suppressChangeEvents = true;
        _propertyValue = param.Clone();
        EnsureFontExists(_propertyValue.FamilyName);
        SelectedFont = _propertyValue.FamilyName;
        IsBold = _propertyValue.IsBold;
        IsItalic = _propertyValue.IsItalic;
        _suppressChangeEvents = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _selectionState.SelectionChanged -= OnSelectionChanged;
            _projectState.TimelineChanged -= OnTimelineChanged;
        }

        base.Dispose(disposing);
    }
}