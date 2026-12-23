using System;
using System.Collections.Generic;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;

namespace Metasia.Editor.Views.Behaviors
{
    /// <summary>
    /// ドラッグで項目の並び順を変更するときにMoveCommandへ渡す要求
    /// </summary>
    public sealed record ItemReorderRequest(int OldIndex, int NewIndex);

    /// <summary>
    /// ItemsControlの項目をドラッグで並び替えるビヘイビア。
    /// ドラッグを確定するとMoveCommandへItemReorderRequestを渡すので、項目の移動と保存はViewModelが行う。
    /// TabControl、ListBox、ItemsControlのいずれにも適用できる。
    /// 項目のコンテナがすべて生成済みになるレイアウトが対象で、仮想化されたItemsControlでは画面外の
    /// 項目のコンテナが無いため並び替えできない。
    /// </summary>
    public class ReorderableItemsBehavior : Behavior<ItemsControl>
    {
        private const double DefaultDragThreshold = 4.0;

        public static readonly StyledProperty<ICommand?> MoveCommandProperty =
            AvaloniaProperty.Register<ReorderableItemsBehavior, ICommand?>(nameof(MoveCommand));

        public static readonly StyledProperty<double> DragThresholdProperty =
            AvaloniaProperty.Register<ReorderableItemsBehavior, double>(nameof(DragThreshold), DefaultDragThreshold);

        public ICommand? MoveCommand
        {
            get => GetValue(MoveCommandProperty);
            set => SetValue(MoveCommandProperty, value);
        }

        /// <summary>
        /// ドラッグを開始するとみなす移動距離
        /// </summary>
        public double DragThreshold
        {
            get => GetValue(DragThresholdProperty);
            set => SetValue(DragThresholdProperty, value);
        }

        private int _pressedIndex = -1;
        private int _dragOldIndex = -1;
        private Point _pressPosition;
        private Point _grabOffset;
        private Size _dragContainerSize;
        private bool _isDragging;
        private List<Rect>? _dragItemBounds;
        private bool _dragHorizontal;
        private AdornerLayer? _adornerLayer;
        private ReorderAdorner? _adorner;
        private TopLevel? _topLevel;
        private IPointer? _pressPointer;
        private IPointer? _dragPointer;

        protected override void OnAttached()
        {
            base.OnAttached();
            if (AssociatedObject is null)
            {
                return;
            }

            AssociatedObject.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            AssociatedObject.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
            AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
            AssociatedObject.AddHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
            AssociatedObject.DetachedFromVisualTree += OnAssociatedObjectDetachedFromVisualTree;
        }

        protected override void OnDetaching()
        {
            base.OnDetaching();
            if (AssociatedObject is null)
            {
                return;
            }

            EndDrag(pointer: null);
            AssociatedObject.DetachedFromVisualTree -= OnAssociatedObjectDetachedFromVisualTree;
            AssociatedObject.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            AssociatedObject.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
            AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            AssociatedObject.RemoveHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost);
        }

        private void OnAssociatedObjectDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            EndDrag(null);
        }

        private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (AssociatedObject is null || _isDragging)
            {
                return;
            }

            ResetPress();

            if (!e.GetCurrentPoint(AssociatedObject).Properties.IsLeftButtonPressed)
            {
                return;
            }

            var index = FindContainerIndex(e.Source);
            if (index < 0)
            {
                return;
            }

            _pressedIndex = index;
            _pressPosition = e.GetPosition(AssociatedObject);
            _pressPointer = e.Pointer;
        }

        private void OnPointerMoved(object? sender, PointerEventArgs e)
        {
            if (AssociatedObject is null)
            {
                return;
            }

            if (_isDragging)
            {
                if (!ReferenceEquals(e.Pointer, _dragPointer))
                {
                    return;
                }

                UpdateDrag(e.GetPosition(AssociatedObject));
                e.Handled = true;
                return;
            }

            if (_pressedIndex < 0 || !ReferenceEquals(e.Pointer, _pressPointer))
            {
                return;
            }

            if (!e.GetCurrentPoint(AssociatedObject).Properties.IsLeftButtonPressed)
            {
                ResetPress();
                return;
            }

            var position = e.GetPosition(AssociatedObject);
            var threshold = DragThreshold > 0 ? DragThreshold : DefaultDragThreshold;
            var deltaX = position.X - _pressPosition.X;
            var deltaY = position.Y - _pressPosition.Y;
            if (deltaX * deltaX + deltaY * deltaY < threshold * threshold)
            {
                return;
            }

            if (StartDrag(e.Pointer, position))
            {
                e.Handled = true;
            }
        }

        private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (AssociatedObject is null)
            {
                return;
            }

            if (!_isDragging)
            {
                ResetPress();
                return;
            }

            if (!ReferenceEquals(e.Pointer, _dragPointer))
            {
                return;
            }

            var oldIndex = _dragOldIndex;
            if (_dragItemBounds is null ||
                oldIndex < 0 ||
                oldIndex >= AssociatedObject.ItemCount ||
                AssociatedObject.ItemCount != _dragItemBounds.Count)
            {
                EndDrag(e.Pointer);
                e.Handled = true;
                return;
            }

            var slot = ReorderLayout.ComputeSlot(_dragItemBounds, _dragHorizontal, e.GetPosition(AssociatedObject));
            var newIndex = ReorderLayout.ResolveDropIndex(oldIndex, slot);

            EndDrag(e.Pointer);
            e.Handled = true;

            if (newIndex == oldIndex)
            {
                return;
            }

            var request = new ItemReorderRequest(oldIndex, newIndex);
            if (MoveCommand?.CanExecute(request) == true)
            {
                MoveCommand.Execute(request);
            }
        }

        private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
        {
            if (_isDragging)
            {
                EndDrag(null);
            }
            else
            {
                ResetPress();
            }
        }

        private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _isDragging)
            {
                EndDrag(null);
                e.Handled = true;
            }
        }

        private int FindContainerIndex(object? source)
        {
            if (AssociatedObject is null || source is not Visual visual)
            {
                return -1;
            }

            foreach (var ancestor in visual.GetSelfAndVisualAncestors())
            {
                if (IsInteractiveControl(ancestor))
                {
                    return -1;
                }

                if (ancestor is Control control)
                {
                    var index = AssociatedObject.IndexFromContainer(control);
                    if (index >= 0)
                    {
                        return index;
                    }
                }

                if (ReferenceEquals(ancestor, AssociatedObject))
                {
                    break;
                }
            }

            return -1;
        }

        private bool StartDrag(IPointer pointer, Point position)
        {
            if (AssociatedObject is null || _pressedIndex < 0)
            {
                ResetPress();
                return false;
            }

            if (AssociatedObject.ContainerFromIndex(_pressedIndex) is not Control container)
            {
                ResetPress();
                return false;
            }

            var bounds = CaptureItemBounds();
            if (bounds is null || bounds.Count < 2)
            {
                ResetPress();
                return false;
            }

            var origin = container.TranslatePoint(new Point(0, 0), AssociatedObject);
            if (origin is null)
            {
                ResetPress();
                return false;
            }

            try
            {
                _isDragging = true;
                _dragOldIndex = _pressedIndex;
                _dragItemBounds = bounds;
                _dragHorizontal = ReorderLayout.IsHorizontal(bounds);
                _dragContainerSize = container.Bounds.Size;
                _grabOffset = _pressPosition - origin.Value;

                _adorner = new ReorderAdorner(CreateSnapshot(container))
                {
                    IsHitTestVisible = false
                };
                _adornerLayer = AdornerLayer.GetAdornerLayer(AssociatedObject);
                if (_adornerLayer is not null)
                {
                    AdornerLayer.SetAdorner(AssociatedObject, _adorner);
                }

                _topLevel = TopLevel.GetTopLevel(AssociatedObject);
                _topLevel?.AddHandler(InputElement.KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);

                _dragPointer = pointer;
                pointer.Capture(AssociatedObject);
                UpdateDrag(position);
                return true;
            }
            catch (Exception ex)
            {
                AppLogging.For(typeof(ReorderableItemsBehavior)).LogWarning(ex, "ドラッグを開始できませんでした。");
                EndDrag(null);
                return false;
            }
        }

        private static bool IsInteractiveControl(Visual visual)
        {
            return visual is Button or ToggleButton or TextBox or ComboBox or Slider or NumericUpDown or ToggleSwitch or AutoCompleteBox;
        }

        private void UpdateDrag(Point position)
        {
            if (_adorner is null || _dragItemBounds is null)
            {
                return;
            }

            var ghostBounds = new Rect(new Point(position.X - _grabOffset.X, position.Y - _grabOffset.Y), _dragContainerSize);
            var slot = ReorderLayout.ComputeSlot(_dragItemBounds, _dragHorizontal, position);
            var indicator = ReorderLayout.CreateIndicatorBounds(_dragItemBounds, _dragHorizontal, slot);
            _adorner.Update(ghostBounds, indicator);
        }

        private void EndDrag(IPointer? pointer)
        {
            if (!_isDragging)
            {
                ResetPress();
                return;
            }

            _isDragging = false;
            pointer ??= _dragPointer;
            _dragPointer = null;

            if (_topLevel is not null)
            {
                _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnTopLevelKeyDown);
                _topLevel = null;
            }

            if (AssociatedObject is not null && _adornerLayer is not null)
            {
                AdornerLayer.SetAdorner(AssociatedObject, null);
            }

            _adorner?.DisposeSnapshot();
            _adorner = null;
            _adornerLayer = null;
            _dragItemBounds = null;

            if (pointer is not null && ReferenceEquals(pointer.Captured, AssociatedObject))
            {
                pointer.Capture(null);
            }

            ResetPress();
        }

        private void ResetPress()
        {
            _pressedIndex = -1;
            _dragOldIndex = -1;
            _pressPointer = null;
        }

        private List<Rect>? CaptureItemBounds()
        {
            if (AssociatedObject is null)
            {
                return null;
            }

            var count = AssociatedObject.ItemCount;
            var bounds = new List<Rect>(count);
            for (var i = 0; i < count; i++)
            {
                if (AssociatedObject.ContainerFromIndex(i) is not Control container || !container.IsVisible)
                {
                    return null;
                }

                var origin = container.TranslatePoint(new Point(0, 0), AssociatedObject);
                if (origin is null)
                {
                    return null;
                }

                bounds.Add(new Rect(origin.Value, container.Bounds.Size));
            }

            return bounds;
        }

        private static IImage? CreateSnapshot(Control container)
        {
            if (container.Bounds.Width <= 0 || container.Bounds.Height <= 0)
            {
                return null;
            }

            RenderTargetBitmap? bitmap = null;
            try
            {
                var scaling = TopLevel.GetTopLevel(container)?.RenderScaling ?? 1.0;
                var pixelSize = new PixelSize(
                    Math.Max(1, (int)Math.Ceiling(container.Bounds.Width * scaling)),
                    Math.Max(1, (int)Math.Ceiling(container.Bounds.Height * scaling)));
                bitmap = new RenderTargetBitmap(pixelSize, new Vector(96 * scaling, 96 * scaling));
                bitmap.Render(container);
                return bitmap;
            }
            catch (Exception ex)
            {
                bitmap?.Dispose();
                AppLogging.For(typeof(ReorderableItemsBehavior)).LogWarning(ex, "ドラッグ中のプレビュー画像を作成できませんでした。");
                return null;
            }
        }

        private sealed class ReorderAdorner : Control
        {
            private static readonly IBrush IndicatorBrush = new SolidColorBrush(Color.FromRgb(0x3E, 0x8E, 0xF7));
            private readonly IImage? _ghostImage;
            private Rect _ghostBounds;
            private Rect? _indicatorBounds;

            public ReorderAdorner(IImage? ghostImage)
            {
                _ghostImage = ghostImage;
            }

            public void Update(Rect ghostBounds, Rect? indicatorBounds)
            {
                _ghostBounds = ghostBounds;
                _indicatorBounds = indicatorBounds;
                InvalidateVisual();
            }

            public void DisposeSnapshot()
            {
                if (_ghostImage is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            public override void Render(DrawingContext context)
            {
                base.Render(context);

                if (_indicatorBounds is { } indicator)
                {
                    context.FillRectangle(IndicatorBrush, indicator, 1f);
                }

                if (_ghostImage is not null)
                {
                    using (context.PushOpacity(0.6))
                    {
                        context.DrawImage(_ghostImage, _ghostBounds);
                    }
                }
            }
        }
    }

    /// <summary>
    /// ドラッグ中の項目の並びから、経路上の座標とドロップ先のインデックスを計算する。
    /// </summary>
    internal static class ReorderLayout
    {
        internal static bool IsHorizontal(IReadOnlyList<Rect> bounds)
        {
            if (bounds.Count < 2)
            {
                return false;
            }

            var first = bounds[0].Center;
            var last = bounds[^1].Center;
            return Math.Abs(last.X - first.X) >= Math.Abs(last.Y - first.Y);
        }

        /// <summary>
        /// ポインター位置が項目の間のどの挿入位置に当たるかを返す。0が先頭、bounds.Countが末尾。
        /// </summary>
        internal static int ComputeSlot(IReadOnlyList<Rect> bounds, bool horizontal, Point position)
        {
            var axisPosition = horizontal ? position.X : position.Y;
            var slot = 0;
            foreach (var rect in bounds)
            {
                var center = horizontal ? rect.Center.X : rect.Center.Y;
                if (center < axisPosition)
                {
                    slot++;
                }
            }

            return slot;
        }

        /// <summary>
        /// 挿入位置を、元のインデックスにある項目を抜いた後の移動先インデックスに変換する。
        /// </summary>
        internal static int ResolveDropIndex(int oldIndex, int slot)
        {
            return slot > oldIndex ? slot - 1 : slot;
        }

        internal static Rect CreateIndicatorBounds(IReadOnlyList<Rect> bounds, bool horizontal, int slot)
        {
            var union = bounds[0];
            for (var i = 1; i < bounds.Count; i++)
            {
                union = union.Union(bounds[i]);
            }

            const double thickness = 2.0;
            if (horizontal)
            {
                var x = slot <= 0
                    ? bounds[0].Left
                    : slot >= bounds.Count
                        ? bounds[^1].Right
                        : (bounds[slot - 1].Right + bounds[slot].Left) / 2;
                return new Rect(x - thickness / 2, union.Top, thickness, union.Height);
            }
            else
            {
                var y = slot <= 0
                    ? bounds[0].Top
                    : slot >= bounds.Count
                        ? bounds[^1].Bottom
                        : (bounds[slot - 1].Bottom + bounds[slot].Top) / 2;
                return new Rect(union.Left, y - thickness / 2, union.Width, thickness);
            }
        }
    }
}
