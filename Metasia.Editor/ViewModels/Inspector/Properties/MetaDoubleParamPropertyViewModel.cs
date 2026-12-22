using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaDoubleParamPropertyViewModel : ViewModelBase, IDisposable
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public string PropertyValueText
    {
        get => _propertyValueText;
        set
        {
            if (_propertyValueText == value)
            {
                return;
            }

            var previous = _propertyValueText;
            _propertyValueText = value;
            this.RaisePropertyChanged();

            TryValueEnter(previous);
        }
    }

    public double PropertyValue
    {
        get => _propertyValue;
        set
        {
            if (_suppressChangeEvents)
            {
                _propertyValue = value;
                _propertyValueText = value.ToString(CultureInfo.InvariantCulture);
                _sliderValue = value;
                return;
            }

            if (Math.Abs(_propertyValue - value) < double.Epsilon)
            {
                return;
            }

            var previous = _propertyValue;
            _propertyValue = value;
            _propertyValueText = value.ToString(CultureInfo.InvariantCulture);

            if (Math.Abs(_sliderValue - value) > double.Epsilon)
            {
                _sliderValue = value;
                this.RaisePropertyChanged(nameof(SliderValue));
            }

            this.RaisePropertyChanged();

            TryValueEnter(previous.ToString(CultureInfo.InvariantCulture));
        }
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    public double Min
    {
        get => _min;
        set => this.RaiseAndSetIfChanged(ref _min, value);
    }

    public double Max
    {
        get => _max;
        set => this.RaiseAndSetIfChanged(ref _max, value);
    }

    public double RecommendMin
    {
        get => _recommendMin;
        set => this.RaiseAndSetIfChanged(ref _recommendMin, value);
    }

    public double RecommendMax
    {
        get => _recommendMax;
        set => this.RaiseAndSetIfChanged(ref _recommendMax, value);
    }

    public double SliderValue
    {
        get => _sliderValue;
        set
        {
            var clamped = Math.Max(_recommendMin, Math.Min(_recommendMax, value));
            if (Math.Abs(_sliderValue - clamped) < double.Epsilon)
            {
                return;
            }

            _sliderValue = clamped;
            this.RaisePropertyChanged();

            if (Math.Abs(_propertyValue - clamped) > double.Epsilon)
            {
                PropertyValue = clamped;
            }
        }
    }

    private string _propertyDisplayName = string.Empty;
    private string _propertyValueText = string.Empty;
    private string _propertyIdentifier = string.Empty;
    private double _propertyValue;
    private double _sliderValue;
    private double _min = double.MinValue;
    private double _max = double.MaxValue;
    private double _recommendMin = double.MinValue;
    private double _recommendMax = double.MaxValue;
    private MetaDoubleParam _targetParam;
    private ISelectionState _selectionState;
    private IEditingService _editingService;
    private IProjectState _projectState;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;

    private bool _isInteracting = false;
    private double _beforeValue = 0;
    private bool _suppressChangeEvents = false;

    public MetaDoubleParamPropertyViewModel(
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        MetaDoubleParam target,
        double min = double.MinValue,
        double max = double.MaxValue,
        double recommendMin = double.MinValue,
        double recommendMax = double.MaxValue,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _propertyDisplayName = propertyIdentifier;
        _targetParam = target;
        _propertyValue = target.Value;
        _propertyValueText = target.Value.ToString(CultureInfo.InvariantCulture);
        _sliderValue = target.Value;
        _propertyIdentifier = propertyIdentifier;
        _min = min;
        _max = max;
        _recommendMin = recommendMin;
        _recommendMax = recommendMax;
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;

        _projectState.TimelineChanged += OnTimelineChanged;

        InteractionStartedCommand = ReactiveCommand.Create(StartInteraction);
        InteractionCompletedCommand = ReactiveCommand.Create(EndInteraction);
    }

    public ICommand InteractionStartedCommand { get; }
    public ICommand InteractionCompletedCommand { get; }

    private void OnTimelineChanged()
    {
        RefreshPropertyValue();
    }

    private void RefreshPropertyValue()
    {
        var clip = _selectionState.CurrentSelectedClip ?? _selectionState.SelectedClips.FirstOrDefault();
        if (clip is null) return;

        var properties = ObjectPropertyFinder.FindEditableProperties(clip);
        var property = properties.FirstOrDefault(x => x.Identifier == _propertyIdentifier && x.Type == typeof(MetaDoubleParam));
        if (property?.PropertyValue is MetaDoubleParam doubleParam)
        {
            _suppressChangeEvents = true;
            _propertyValue = doubleParam.Value;
            _propertyValueText = doubleParam.Value.ToString(CultureInfo.InvariantCulture);
            _sliderValue = doubleParam.Value;

            this.RaisePropertyChanged(nameof(PropertyValue));
            this.RaisePropertyChanged(nameof(PropertyValueText));
            this.RaisePropertyChanged(nameof(SliderValue));
            _suppressChangeEvents = false;
        }
    }

    private void TryValueEnter(string previousText)
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isInteracting)
        {
            return;
        }

        if (!double.TryParse(_propertyValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double currentValue))
        {
            return;
        }

        currentValue = Math.Max(_min, Math.Min(_max, currentValue));
        if (Math.Abs(_propertyValue - currentValue) > double.Epsilon)
        {
            try
            {
                _suppressChangeEvents = true;
                _propertyValue = currentValue;
                _propertyValueText = currentValue.ToString(CultureInfo.InvariantCulture);

                if (Math.Abs(_sliderValue - currentValue) > double.Epsilon)
                {
                    _sliderValue = currentValue;
                    this.RaisePropertyChanged(nameof(SliderValue));
                }

                this.RaisePropertyChanged(nameof(PropertyValue));
                this.RaisePropertyChanged(nameof(PropertyValueText));
            }
            finally
            {
                _suppressChangeEvents = false;
            }
        }

        PreviewUpdateDoubleValue(_beforeValue, currentValue);
    }

    private void StartInteraction()
    {
        _isInteracting = true;
        _beforeValue = _propertyValue;
    }

    private void EndInteraction()
    {
        _isInteracting = false;
        var beforeValue = _beforeValue;

        if (double.TryParse(_propertyValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double currentValue))
        {
            currentValue = Math.Max(_min, Math.Min(_max, currentValue));
            if (Math.Abs(currentValue - beforeValue) > double.Epsilon)
            {
                UpdateDoubleValue(beforeValue, currentValue);
            }
        }
    }

    private void UpdateDoubleValue(double beforeValue, double value)
    {
        ApplyDoubleValue(beforeValue, value, preview: false);
    }

    private void PreviewUpdateDoubleValue(double beforeValue, double value)
    {
        ApplyDoubleValue(beforeValue, value, preview: true);
    }

    private void ApplyDoubleValue(double beforeValue, double value, bool preview)
    {
        var targets = ResolveTargets();
        if (targets.Count == 0)
        {
            return;
        }

        var difference = value - beforeValue;
        void Apply(IEditSession session)
        {
            foreach (var target in targets)
            {
                if (target.PropertyValue is MetaDoubleParam param)
                {
                    session.SetDoubleParamValue(param, param.Value + difference);
                }
            }
        }

        if (preview)
        {
            _editingService.PreviewEdit("数値プロパティを変更", Apply);
        }
        else
        {
            _editingService.Edit("数値プロパティを変更", Apply);
        }
    }

    private List<TimelineInteractor.EditablePropertyTarget> ResolveTargets()
    {
        return TimelineInteractor.ResolveEditablePropertyTargets(
            _selectionState, _owner, _propertyIdentifier, typeof(MetaDoubleParam), _allowMultiClipApply);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_projectState != null)
            {
                _projectState.TimelineChanged -= OnTimelineChanged;
            }
        }
    }
}
