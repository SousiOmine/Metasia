using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.Types;
using ReactiveUI;
using ReactiveUI.Binding;
using RxVoid = ReactiveUI.Primitives.RxVoid;

namespace Metasia.Editor.ViewModels.Dialogs;

public class ObjectTypeInfo
{
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Identifier { get; set; } = string.Empty;
    public TypeKind Kind { get; set; }
}

public class NewObjectSelectViewModel : ViewModelBase
{
    public ReactiveCommand<RxVoid, IMetasiaObject?> OkCommand { get; }
    public ReactiveCommand<RxVoid, IMetasiaObject?> CancelCommand { get; }

    public ObservableCollection<ObjectTypeInfo> AvailableObjectTypes { get; } = new();
    public ObservableCollection<ObjectTypeInfo> FilteredObjectTypes { get; } = new();

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set => this.RaiseAndSetIfChanged(ref _searchText, value);
    }

    private ObjectTypeInfo? _selectedObjectType;
    public ObjectTypeInfo? SelectedObjectType
    {
        get => _selectedObjectType;
        set => this.RaiseAndSetIfChanged(ref _selectedObjectType, value);
    }

    public enum TargetType
    {
        Clip,
        AudioEffect,
        VisualEffect
    }

    private readonly Collection<TargetType> _targetTypes = new();
    private readonly ITypeCatalog _typeCatalog;

    public NewObjectSelectViewModel(ITypeCatalog typeCatalog, params TargetType[] targetTypes)
    {
        _typeCatalog = typeCatalog ?? throw new ArgumentNullException(nameof(typeCatalog));
        foreach (var type in targetTypes)
        {
            _targetTypes.Add(type);
        }

        LoadAvailableObjectTypes();

        var canExecuteOk = this.WhenAnyValue(x => x.SelectedObjectType)
            .Select(selected => selected is not null);

        OkCommand = ReactiveCommand.Create(() => CreateSelectedObject(), canExecuteOk);

        CancelCommand = ReactiveCommand.Create(() => (IMetasiaObject?)null);

        var searchTextChanged = this.WhenAnyValue(x => x.SearchText)
            .Throttle(TimeSpan.FromMilliseconds(300));
        BindingSchedulers.ObserveOnSequencer(searchTextChanged, RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => FilterObjectTypes());
    }

    private IMetasiaObject? CreateSelectedObject()
    {
        if (SelectedObjectType is null)
        {
            return null;
        }

        return SelectedObjectType.Kind switch
        {
            TypeKind.Clip => _typeCatalog.CreateClip(SelectedObjectType.Identifier),
            TypeKind.VisualEffect => _typeCatalog.CreateVisualEffect(SelectedObjectType.Identifier),
            TypeKind.AudioEffect => _typeCatalog.CreateAudioEffect(SelectedObjectType.Identifier),
            _ => null
        };
    }

    private void LoadAvailableObjectTypes()
    {
        AvailableObjectTypes.Clear();

        foreach (var targetType in _targetTypes.Distinct())
        {
            TypeKind kind = targetType switch
            {
                TargetType.Clip => TypeKind.Clip,
                TargetType.AudioEffect => TypeKind.AudioEffect,
                TargetType.VisualEffect => TypeKind.VisualEffect,
                _ => throw new ArgumentOutOfRangeException(nameof(targetType))
            };

            string suffix = kind == TypeKind.Clip ? "オブジェクトを追加します" : "エフェクトを追加します";
            var entries = _typeCatalog.GetTypes(kind)
                .OrderBy(entry => entry.PluginIdentifier is null ? 0 : 1)
                .ThenBy(entry => entry.TypeId, StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                AvailableObjectTypes.Add(new ObjectTypeInfo
                {
                    DisplayName = entry.DisplayName,
                    Description = entry.DisplayName + suffix,
                    Identifier = entry.TypeId,
                    Kind = entry.Kind
                });
            }
        }

        FilterObjectTypes();

        if (FilteredObjectTypes.Count > 0)
        {
            SelectedObjectType = FilteredObjectTypes[0];
        }
    }

    private void FilterObjectTypes()
    {
        FilteredObjectTypes.Clear();

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            foreach (var item in AvailableObjectTypes)
            {
                FilteredObjectTypes.Add(item);
            }
        }
        else
        {
            var searchText = SearchText.ToLowerInvariant();
            var filteredItems = AvailableObjectTypes.Where(item =>
                item.DisplayName.ToLowerInvariant().Contains(searchText) ||
                item.Description.ToLowerInvariant().Contains(searchText) ||
                item.Identifier.ToLowerInvariant().Contains(searchText));

            foreach (var item in filteredItems)
            {
                FilteredObjectTypes.Add(item);
            }
        }

        if (SelectedObjectType is null || !FilteredObjectTypes.Contains(SelectedObjectType))
        {
            SelectedObjectType = FilteredObjectTypes.FirstOrDefault();
        }
    }
}
