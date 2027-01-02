using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Coordinate;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.ViewModels.Inspector.Properties.Components;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MetaNumberParamPropertyViewModel : ViewModelBase
{
    private readonly IMetaNumberCoordPointViewModelFactory _coordPointViewModelFactory;
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public ObservableCollection<MetaNumberCoordPointViewModel> CoordPoints { get; } = new();

    public string PropertyValueText
    {
        get => _propertyValueText;
        set => this.RaiseAndSetIfChanged(ref _propertyValueText, value);
    }

    public MetaNumberParam<double> PropertyValue
    {
        get => _propertyValue;
        set => this.RaiseAndSetIfChanged(ref _propertyValue, value);
    }

    public string PropertyIdentifier
    {
        get => _propertyIdentifier;
        set => this.RaiseAndSetIfChanged(ref _propertyIdentifier, value);
    }

    public bool IsMovable
    {
        get => _isMovable;
        set => this.RaiseAndSetIfChanged(ref _isMovable, value);
    }

    public ICommand AddMoveCommand { get; }
    public ICommand RemoveMoveCommand { get; }

    private string _propertyDisplayName = string.Empty;
    private string _propertyValueText = string.Empty;
    private string _propertyIdentifier = string.Empty;
    private MetaNumberParam<double> _propertyValue;
    private double _min = double.MinValue;
    private double _max = double.MaxValue;
    private double _recommendedMin = double.MinValue;
    private double _recommendedMax = double.MaxValue;
    private ISelectionState _selectionState;
    private IEditingService _editingService;
    private IProjectState _projectState;
    private bool _isMovable;
    private bool _allowMultiClipApply;
    private IMetasiaObject? _owner;
    private bool _disposed;
    public MetaNumberParamPropertyViewModel(
        IMetaNumberCoordPointViewModelFactory coordPointViewModelFactory,
        ISelectionState selectionState,
        string propertyIdentifier,
        IEditingService editingService,
        IProjectState projectState,
        MetaNumberParam<double> target,
        double min = double.MinValue,
        double max = double.MaxValue,
        double recommendedMin = double.MinValue,
        double recommendedMax = double.MaxValue,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null)
    {
        _coordPointViewModelFactory = coordPointViewModelFactory;
        _propertyDisplayName = propertyIdentifier;
        _propertyValueText = "100(仮)";
        _propertyIdentifier = propertyIdentifier;
        _propertyValue = target;
        _min = min;
        _max = max;
        _recommendedMin = recommendedMin;
        _recommendedMax = recommendedMax;
        _selectionState = selectionState;
        _editingService = editingService;
        _projectState = projectState;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _projectState.TimelineChanged += OnTimelineChanged;

        AddMoveCommand = ReactiveCommand.Create(AddMove);

        RemoveMoveCommand = ReactiveCommand.Create(RemoveMove);

        RestructureParams();
    }

    public void UpdatePointValue(CoordPoint targetCoordPoint, double beforeValue, double value)
    {
        var points = new List<CoordPoint> { _propertyValue.StartPoint, _propertyValue.EndPoint };
        points.AddRange(_propertyValue.Params);
        var targetPoint = points.FirstOrDefault(x => x.Id == targetCoordPoint.Id);
        if (targetPoint is null)
        {
            return;
        }

        if (_allowMultiClipApply)
        {
            var targets = GetTargetPointParams(targetPoint);
            if (targets.Count == 0)
            {
                return;
            }

            var difference = value - beforeValue;
            _editingService.Edit("キーフレームの値を変更", session =>
            {
                foreach (var target in targets)
                {
                    session.SetNumberPointValue(target.Param, target.Point, target.Point.Value + difference);
                }
            });
        }
        else
        {
            var difference = value - beforeValue;
            _editingService.Edit("キーフレームの値を変更", session => session.SetNumberPointValue(_propertyValue, targetPoint, targetPoint.Value + difference));
        }
    }

    private List<(MetaNumberParam<double> Param, CoordPoint Point)> GetTargetPointParams(CoordPoint sourcePoint)
    {
        var targets = new List<(MetaNumberParam<double>, CoordPoint)>();
        var resolved = TimelineInteractor.ResolveEditablePropertyTargets(
            _selectionState, _owner, _propertyIdentifier, typeof(MetaNumberParam<double>), allowMultiClipApply: true);
        foreach (var target in resolved)
        {
            if (target.PropertyValue is not MetaNumberParam<double> param)
            {
                continue;
            }

            var points = new List<CoordPoint> { param.StartPoint, param.EndPoint };
            points.AddRange(param.Params);
            var point = points.FirstOrDefault(x => x.Id == sourcePoint.Id);
            if (point is null && !param.IsMovable)
            {
                point = param.StartPoint;
            }
            if (point is not null)
            {
                targets.Add((param, point));
            }
        }

        return targets;
    }

    public void PreviewUpdatePointValue(CoordPoint targetCoordPoint, double beforeValue, double value)
    {
        var points = new List<CoordPoint> { _propertyValue.StartPoint, _propertyValue.EndPoint };
        points.AddRange(_propertyValue.Params);
        var targetPoint = points.FirstOrDefault(x => x.Id == targetCoordPoint.Id);
        if (targetPoint is null)
        {
            return;
        }

        if (_allowMultiClipApply)
        {
            var targets = GetTargetPointParams(targetPoint);
            if (targets.Count == 0)
            {
                return;
            }

            var difference = value - beforeValue;
            _editingService.PreviewEdit("キーフレームの値を変更", session =>
            {
                foreach (var target in targets)
                {
                    session.SetNumberPointValue(target.Param, target.Point, target.Point.Value + difference);
                }
            });
        }
        else
        {
            var difference = value - beforeValue;
            _editingService.PreviewEdit("キーフレームの値を変更", session =>
                session.SetNumberPointValue(_propertyValue, targetPoint, targetPoint.Value + difference));
        }
    }

    public void UpdatePointFrame(CoordPoint targetCoordPoint, int beforeFrame, int frame)
    {
        var points = new List<CoordPoint> { _propertyValue.StartPoint, _propertyValue.EndPoint };
        points.AddRange(_propertyValue.Params);
        var targetPoint = points.FirstOrDefault(x => x.Id == targetCoordPoint.Id);
        if (targetPoint is not null)
        {
            _editingService.Edit("キーフレームのフレームを変更", session => session.MoveNumberPoint(_propertyValue, targetPoint, frame));
        }
    }

    public void PreviewUpdatePointFrame(CoordPoint targetCoordPoint, int beforeFrame, int frame)
    {
        var points = new List<CoordPoint> { _propertyValue.StartPoint, _propertyValue.EndPoint };
        points.AddRange(_propertyValue.Params);
        var targetPoint = points.FirstOrDefault(x => x.Id == targetCoordPoint.Id);
        if (targetPoint is not null)
        {
            _editingService.PreviewEdit("キーフレームのフレームを変更", session => session.MoveNumberPoint(_propertyValue, targetPoint, frame));
        }
    }

    public void AddPointRequest(CoordPoint from)
    {
        var points = new List<CoordPoint> { _propertyValue.StartPoint };
        points.AddRange(_propertyValue.Params);
        points.Add(_propertyValue.EndPoint);
        var index = points.IndexOf(from);
        if (index < 0)
        {
            return;
        }

        CoordPoint newPoint = new();
        if (index == points.Count - 1)
        {
            var beforePoint = points[index - 1];
            var afterPoint = points[index];

            newPoint.Frame = beforePoint.Frame + (afterPoint.Frame - beforePoint.Frame) / 2;
            newPoint.Value = beforePoint.Value;
        }
        else
        {
            var beforePoint = points[index];
            var afterPoint = points[index + 1];

            newPoint.Frame = beforePoint.Frame + (afterPoint.Frame - beforePoint.Frame) / 2;
            newPoint.Value = beforePoint.Value;
        }

        _editingService.Edit("キーフレームの追加", session => session.AddNumberPoint(_propertyValue, newPoint));
    }

    public void RemovePointRequest(CoordPoint target)
    {
        if (!_propertyValue.Params.Contains(target))
        {
            return;
        }

        _editingService.Edit("キーフレームの削除", session => session.RemoveNumberPoint(_propertyValue, target));
    }

    private void OnTimelineChanged()
    {
        if (_disposed)
        {
            return;
        }

        if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
        {
            RestructureParams();
            return;
        }

        Dispatcher.UIThread.Post(RestructureParams);
    }

    private void RestructureParams()
    {
        if (_disposed)
        {
            return;
        }

        IsMovable = _propertyValue.IsMovable;
        var desiredPoints = new List<(CoordPoint, MetaNumberCoordPointViewModel.PointType)>
        {

        };
        if (_propertyValue.IsMovable)
        {
            desiredPoints.Add((_propertyValue.StartPoint, MetaNumberCoordPointViewModel.PointType.Start));
            foreach (var param in _propertyValue.Params)
            {
                desiredPoints.Add((param, MetaNumberCoordPointViewModel.PointType.Mid));
            }
            desiredPoints.Add((_propertyValue.EndPoint, MetaNumberCoordPointViewModel.PointType.End));
        }
        else
        {
            desiredPoints.Add((_propertyValue.StartPoint, MetaNumberCoordPointViewModel.PointType.Single));
        }

        // 不要になったポイントは削除
        for (int i = CoordPoints.Count - 1; i >= 0; i--)
        {
            var existingPoint = CoordPoints[i];
            var isDesired = desiredPoints.Any(p => p.Item1.Id == existingPoint.TargetId);
            if (!isDesired)
            {
                var removed = CoordPoints[i];
                CoordPoints.RemoveAt(i);
                removed.Dispose();
            }
        }

        for (int i = 0; i < desiredPoints.Count; i++)
        {
            var (point, type) = desiredPoints[i];

            bool existing = CoordPoints.Any(p => p.TargetId == point.Id);
            if (existing)
            {
                //すでに存在するポイントViewModelのインデックスを探索
                var existingPoint = CoordPoints.First(p => p.TargetId == point.Id);
                int existingIndex = CoordPoints.IndexOf(existingPoint);
                // 既存のポイントが正しい位置にない場合は移動
                if (existingIndex != i)
                {
                    var pointToMove = CoordPoints[existingIndex];
                    CoordPoints.Move(existingIndex, i);
                }
            }
            else
            {
                // 新しいポイントを追加
                var newPoint = _coordPointViewModelFactory.Create(this, point, type, _min, _max, _recommendedMin, _recommendedMax);
                CoordPoints.Insert(i, newPoint);
            }
        }
        for (int i = 0; i < CoordPoints.Count; i++)
        {
            var (point, type) = desiredPoints[i];
            CoordPoints[i].RefreshFromTarget(point, type, _min, _max, _recommendedMin, _recommendedMax);
        }
    }


    private void AddMove()
    {
        if (!_propertyValue.IsMovable)
        {
            _editingService.Edit("移動を有効にする", session => session.SetNumberParamMovable(_propertyValue, true));
        }
    }

    private void RemoveMove()
    {
        if (_propertyValue.IsMovable)
        {
            _editingService.Edit("移動を無効にする", session => session.SetNumberParamMovable(_propertyValue, false));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= OnTimelineChanged;
            var points = CoordPoints.ToArray();
            CoordPoints.Clear();
            foreach (var point in points)
            {
                point.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
