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
using Metasia.Editor.Abstractions.Editing;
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

            if (value is null || value.IsSeparator || value.IsHeader)
            {
                if (!_isRebuildingFontList)
                {
                    RestoreSelectedFontItem();
                }
                return;
            }

            _selectedFontItem = value;
            this.RaisePropertyChanged(nameof(SelectedFontItem));

            if (_isRebuildingFontList)
            {
                return;
            }

            if (!string.Equals(_selectedFont, value.Name, StringComparison.CurrentCultureIgnoreCase))
            {
                SelectedFont = value.Name;
            }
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
                NormalizeSelectedFontItem();
                return;
            }
            EnsureFontExists(sanitized);
            this.RaiseAndSetIfChanged(ref _selectedFont, sanitized);
            NormalizeSelectedFontItem();

            if (!_suppressChangeEvents)
            {
                _fontCatalogService.RegisterRecentFont(sanitized);
                AddRecentFont(sanitized);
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
    private readonly Dictionary<string, FontListItem> _recentFontItems = new(StringComparer.CurrentCultureIgnoreCase);

    private readonly ISelectionState _selectionState;
    private readonly IEditingService _editingService;
    private readonly IProjectState _projectState;
    private readonly IFontCatalogService _fontCatalogService;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;

    public MetaFontParamPropertyViewModel(
        ISelectionState selectionState,
        IEditingService editingService,
        IProjectState projectState,
        string propertyIdentifier,
        MetaFontParam target,
        IEnumerable<string> installedFonts,
        IFontCatalogService fontCatalogService,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(propertyIdentifier);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(installedFonts);
        ArgumentNullException.ThrowIfNull(fontCatalogService);

        _selectionState = selectionState;
        _editingService = editingService;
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

        var after = nextValue.Clone();
        var owners = GetTargetOwners().ToList();
        if (owners.Count == 0)
        {
            return;
        }

        _editingService.Edit("フォント設定を変更", session =>
        {
            foreach (var owner in owners)
            {
                session.SetFont(owner, _propertyIdentifier, after);
            }
        });
        _propertyValue = after;
    }

    private IEnumerable<IMetasiaObject> GetTargetOwners()
    {
        if (_allowMultiClipApply)
        {
            foreach (var clip in _selectionState.SelectedClips)
            {
                var target = TimelineInteractor.FindEditablePropertyTargetInClip(clip, _propertyIdentifier, typeof(MetaFontParam));
                if (target is not null)
                {
                    yield return target.Owner;
                }
            }
            yield break;
        }

        var owner = _owner ?? _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (owner is null)
        {
            yield break;
        }

        var single = TimelineInteractor.FindEditablePropertyTarget(owner, _propertyIdentifier, typeof(MetaFontParam));
        if (single is not null)
        {
            yield return single.Owner;
        }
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
    /// 最近使ったフォント、区切り、通常一覧の順に並べ直す。
    /// 最近使ったフォントは通常一覧にも残すため、同じ名前の項目が2つ存在する。
    /// </summary>
    private void RebuildAvailableFonts()
    {
        var desired = new List<FontListItem>();
        var recentNames = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var recentItems = new List<FontListItem>();

        foreach (var font in _recentFonts)
        {
            if (string.IsNullOrWhiteSpace(font) || !recentNames.Add(font))
            {
                continue;
            }

            recentItems.Add(GetRecentFontItem(font));
        }

        if (recentItems.Count > 0)
        {
            desired.Add(FontListItem.Header);
            desired.AddRange(recentItems);

            if (_allFonts.Count > 0)
            {
                desired.Add(FontListItem.Separator);
            }
        }

        foreach (var font in _allFonts)
        {
            desired.Add(GetFontItem(font));
        }

        _isRebuildingFontList = true;
        try
        {
            AvailableFonts.Clear();
            foreach (var item in desired)
            {
                AvailableFonts.Add(item);
            }

            _selectedFontItem = SelectPreferredFontItem(_selectedFont);
            this.RaisePropertyChanged(nameof(SelectedFontItem));
        }
        finally
        {
            _isRebuildingFontList = false;
        }
    }

    /// <summary>
    /// フォント一覧を最新の最近使ったフォントで並べ直し、選択位置を返す
    /// </summary>
    public int RefreshFontList()
    {
        RebuildAvailableFonts();
        return _selectedFontItem is null ? -1 : AvailableFonts.IndexOf(_selectedFontItem);
    }

    /// <summary>
    /// 現在のフォント名に対応する項目を選び直す。区切りや一覧から消えた項目は選ばない
    /// </summary>
    private void NormalizeSelectedFontItem()
    {
        if (_selectedFontItem is null
            || _selectedFontItem.IsSeparator
            || _selectedFontItem.IsHeader
            || !string.Equals(_selectedFontItem.Name, _selectedFont, StringComparison.CurrentCultureIgnoreCase)
            || !AvailableFonts.Contains(_selectedFontItem))
        {
            _selectedFontItem = SelectPreferredFontItem(_selectedFont);
        }

        this.RaisePropertyChanged(nameof(SelectedFontItem));
    }

    private void RestoreSelectedFontItem()
    {
        NormalizeSelectedFontItem();
    }

    private FontListItem SelectPreferredFontItem(string font)
    {
        if (_recentFonts.Any(name => string.Equals(name, font, StringComparison.CurrentCultureIgnoreCase)))
        {
            return GetRecentFontItem(font);
        }

        return GetFontItem(font);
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

    private FontListItem GetRecentFontItem(string font)
    {
        if (!_recentFontItems.TryGetValue(font, out var item))
        {
            item = new FontListItem(font, isRecent: true);
            _recentFontItems[font] = item;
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