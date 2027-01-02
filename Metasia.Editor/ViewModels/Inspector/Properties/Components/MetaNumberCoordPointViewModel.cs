using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Linq;
using System.Reactive.Disposables;
using System.Windows.Input;
using Metasia.Core.Coordinate;
using ReactiveUI;
using System.Collections.ObjectModel;
using Metasia.Core.Coordinate.InterpolationLogic;

namespace Metasia.Editor.ViewModels.Inspector.Properties.Components;

public class MetaNumberCoordPointViewModel : ViewModelBase
{
    private readonly IInterpolationLogicMenuItemViewModelFactory _interpolationLogicMenuItemFactory;
    private readonly SerialDisposable _pointFrameSubscription = new();
    private bool _disposed;
    public enum PointType
    {
        Start,
        Mid,
        End,
        Single
    }

    public double PointValue
    {
        get => _pointValue;
        set
        {
            var clamped = Math.Max(Min, Math.Min(Max, value));
            if (AreClose(_pointValue, clamped))
            {
                return;
            }

            var previous = _pointValue;
            _pointValue = clamped;
            this.RaisePropertyChanged();

            var sliderValue = Math.Min(RecommendedMax, Math.Max(RecommendedMin, _pointValue));
            if (!AreClose(_sliderPointValue, sliderValue))
            {
                _sliderPointValue = sliderValue;
                this.RaisePropertyChanged(nameof(SliderPointValue));
            }

            TryValueEnter(previous);
        }
    }

    public double SliderPointValue
    {
        get => _sliderPointValue;
        set
        {
            var clamped = Math.Max(RecommendedMin, Math.Min(RecommendedMax, value));
            if (AreClose(_sliderPointValue, clamped))
            {
                return;
            }

            _sliderPointValue = clamped;
            this.RaisePropertyChanged();

            if (!AreClose(_pointValue, clamped))
            {
                PointValue = clamped;
            }
        }
    }

    public ObservableCollection<InterpolationLogicMenuItemViewModel> InterpolationMenuItems { get; } = [];

    public int PointFrame
    {
        get => _pointFrame;
        set => this.RaiseAndSetIfChanged(ref _pointFrame, value);
    }
    public bool IsSingle
    {
        get => _isSingle;
        set => this.RaiseAndSetIfChanged(ref _isSingle, value);
    }

    public bool IsMidpoint
    {
        get => _isMidpoint;
        set => this.RaiseAndSetIfChanged(ref _isMidpoint, value);
    }

    public string Label
    {
        get => _label;
        set => this.RaiseAndSetIfChanged(ref _label, value);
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
    public double RecommendedMin
    {
        get => _recommendedMin;
        set => this.RaiseAndSetIfChanged(ref _recommendedMin, value);
    }
    public double RecommendedMax
    {
        get => _recommendedMax;
        set => this.RaiseAndSetIfChanged(ref _recommendedMax, value);
    }

    public string TargetId => _target.Id;

    public ICommand AddPointCommand { get; }
    public ICommand RemovePointCommand { get; }

    private double _pointValue;
    private double _sliderPointValue;
    private int _pointFrame;
    private bool _isSingle;
    private bool _isMidpoint;
    private string _label = string.Empty;
    private double _min = double.MinValue;
    private double _max = double.MaxValue;
    private double _recommendedMin = double.MinValue;
    private double _recommendedMax = double.MaxValue;
    private const double _doubleComparisonTolerance = 1e-6;

    private bool _isInteracting = false;
    private bool _isFrameInteracting = false;
    private double _beforeValue = 0;
    private int _beforeFrame = 0;
    private bool _suppressChangeEvents = false;
    private MetaNumberParamPropertyViewModel _parentViewModel;
    private CoordPoint _target;

    public MetaNumberCoordPointViewModel(
        IInterpolationLogicMenuItemViewModelFactory interpolationLogicMenuItemFactory,
        MetaNumberParamPropertyViewModel parentViewModel,
        CoordPoint target,
        PointType pointType = PointType.Start,
        double min = double.MinValue,
        double max = double.MaxValue,
        double recommendedMin = double.MinValue,
        double recommendedMax = double.MaxValue)
    {
        _interpolationLogicMenuItemFactory = interpolationLogicMenuItemFactory;
        _parentViewModel = parentViewModel;
        _target = target;
        RefreshFromTarget(target, pointType, min, max, recommendedMin, recommendedMax);
        _pointFrameSubscription.Disposable = this.WhenAnyValue(vm => vm.PointFrame).Subscribe(_ =>
        {
            TryPreviewFrameChange();
        });
        AddPointCommand = ReactiveCommand.Create(AddPoint);
        RemovePointCommand = ReactiveCommand.Create(RemovePoint);
        InteractionStartedCommand = ReactiveCommand.Create(StartInteraction);
        InteractionCompletedCommand = ReactiveCommand.Create(EndInteraction);
        FrameInteractionStartedCommand = ReactiveCommand.Create(StartFrameInteraction);
        FrameInteractionCompletedCommand = ReactiveCommand.Create(EndFrameInteraction);

        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(LinearLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseInLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseOutLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseInOutLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseInStrongLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseOutStrongLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(EaseInOutStrongLogic)));
        InterpolationMenuItems.Add(_interpolationLogicMenuItemFactory.Create(_parentViewModel.PropertyValue, target, typeof(TeleportLogic)));
    }

    public ICommand InteractionStartedCommand { get; }
    public ICommand InteractionCompletedCommand { get; }
    public ICommand FrameInteractionStartedCommand { get; }
    public ICommand FrameInteractionCompletedCommand { get; }

    public void RefreshFromTarget(
        CoordPoint target,
        PointType pointType,
        double min,
        double max,
        double recommendedMin,
        double recommendedMax)
    {
        _suppressChangeEvents = true;

        _target = target;

        // Update type related flags/labels
        switch (pointType)
        {
            case PointType.Start:
                Label = "始点";
                IsMidpoint = false;
                IsSingle = false;
                break;
            case PointType.Mid:
                Label = "中点";
                IsMidpoint = true;
                IsSingle = false;
                break;
            case PointType.End:
                Label = "終点";
                IsMidpoint = false;
                IsSingle = false;
                break;
            case PointType.Single:
                Label = "移動なし";
                IsSingle = true;
                IsMidpoint = false;
                break;
        }

        Min = min;
        Max = max;
        RecommendedMin = recommendedMin;
        RecommendedMax = recommendedMax;

        // Refresh values
        PointValue = target.Value;
        SliderPointValue = Math.Min(RecommendedMax, Math.Max(RecommendedMin, PointValue));
        PointFrame = target.Frame;

        _suppressChangeEvents = false;
    }

    private void AddPoint()
    {
        _parentViewModel.AddPointRequest(_target);
    }

    private void RemovePoint()
    {
        _parentViewModel.RemovePointRequest(_target);
    }

    private void TryValueEnter(double previousValue)
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isInteracting)
        {
            return;
        }

        _parentViewModel.PreviewUpdatePointValue(_target, _beforeValue, PointValue);
    }

    private static bool AreClose(double left, double right)
    {
        return Math.Abs(left - right) <= _doubleComparisonTolerance;
    }

    private void StartInteraction()
    {
        _isInteracting = true;
        _beforeValue = _pointValue;
    }

    private void EndInteraction()
    {
        _isInteracting = false;
        var beforeValue = _beforeValue;

        if (!AreClose(PointValue, beforeValue))
        {
            _parentViewModel.UpdatePointValue(_target, beforeValue, PointValue);
        }
    }

    private void TryPreviewFrameChange()
    {
        if (_suppressChangeEvents)
        {
            return;
        }

        if (!_isFrameInteracting)
        {
            return;
        }

        if (PointFrame != _beforeFrame)
        {
            _parentViewModel.PreviewUpdatePointFrame(_target, _beforeFrame, PointFrame);
        }
    }

    private void StartFrameInteraction()
    {
        _isFrameInteracting = true;
        _beforeFrame = _pointFrame;
    }

    private void EndFrameInteraction()
    {
        _isFrameInteracting = false;
        var beforeFrame = _beforeFrame;

        if (PointFrame != beforeFrame)
        {
            _parentViewModel.UpdatePointFrame(_target, beforeFrame, PointFrame);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _pointFrameSubscription.Dispose();
            var menuItems = InterpolationMenuItems.ToArray();
            InterpolationMenuItems.Clear();
            foreach (var menuItem in menuItems)
            {
                menuItem.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
