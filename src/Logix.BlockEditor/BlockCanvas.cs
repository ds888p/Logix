using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Logix.Core.Models;

namespace Logix.BlockEditor;

/// <summary>
/// Lightweight retained-mode block surface. It draws the scene in one visual
/// rather than creating a WPF control for every block and wire.
/// </summary>
public sealed class BlockCanvas : FrameworkElement
{
    private const double GridSize = 24;
    private const double BlockWidth = 172;
    private const double BlockHeight = 82;

    private static readonly Brush BackgroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(24, 29, 37)));
    private static readonly Brush GridBrush = Freeze(new SolidColorBrush(Color.FromRgb(42, 49, 60)));
    private static readonly Brush BlockBrush = Freeze(new SolidColorBrush(Color.FromRgb(42, 50, 63)));
    private static readonly Brush BlockHeaderBrush = Freeze(new SolidColorBrush(Color.FromRgb(54, 67, 84)));
    private static readonly Brush SelectedBrush = Freeze(new SolidColorBrush(Color.FromRgb(91, 169, 255)));
    private static readonly Brush TextBrush = Brushes.White;
    private static readonly Brush MutedTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(174, 186, 201)));
    private static readonly Brush PortBrush = Freeze(new SolidColorBrush(Color.FromRgb(113, 190, 255)));
    private static readonly Pen GridPen = MakePen(GridBrush, 1);
    private static readonly Pen WirePen = MakePen(Freeze(new SolidColorBrush(Color.FromRgb(113, 190, 255))), 2);
    private static readonly Pen PortPen = MakePen(Freeze(new SolidColorBrush(Color.FromRgb(24, 29, 37))), 1);
    private static readonly Typeface Typeface = new("Segoe UI");

    private double _zoom = 1;
    private Vector _pan = new(80, 70);
    private BlockNode? _draggingBlock;
    private Point _dragOffset;
    private bool _isPanning;
    private Point _lastPointer;

    public static readonly DependencyProperty BlocksProperty =
        DependencyProperty.Register(
            nameof(Blocks),
            typeof(ObservableCollection<BlockNode>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSceneCollectionChanged));

    public static readonly DependencyProperty ConnectionsProperty =
        DependencyProperty.Register(
            nameof(Connections),
            typeof(ObservableCollection<BlockConnection>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSceneCollectionChanged));

    public static readonly DependencyProperty SelectedBlockProperty =
        DependencyProperty.Register(
            nameof(SelectedBlock),
            typeof(BlockNode),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedBlockChanged));

    public ObservableCollection<BlockNode>? Blocks
    {
        get => (ObservableCollection<BlockNode>?)GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    public ObservableCollection<BlockConnection>? Connections
    {
        get => (ObservableCollection<BlockConnection>?)GetValue(ConnectionsProperty);
        set => SetValue(ConnectionsProperty, value);
    }

    public BlockNode? SelectedBlock
    {
        get => (BlockNode?)GetValue(SelectedBlockProperty);
        set => SetValue(SelectedBlockProperty, value);
    }

    public BlockCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
    }

    private static Brush Freeze(Brush brush)
    {
        if (brush.CanFreeze)
            brush.Freeze();
        return brush;
    }

    private static Pen MakePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        if (pen.CanFreeze)
            pen.Freeze();
        return pen;
    }

    private static void OnSceneCollectionChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        var canvas = (BlockCanvas)dependencyObject;

        if (e.OldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= canvas.OnCollectionChanged;

        if (e.NewValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += canvas.OnCollectionChanged;

        canvas.InvalidateVisual();
    }

    private static void OnSelectedBlockChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
        => ((BlockCanvas)dependencyObject).InvalidateVisual();

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.DrawRectangle(BackgroundBrush, null, new Rect(RenderSize));

        var matrix = new Matrix(_zoom, 0, 0, _zoom, _pan.X, _pan.Y);
        drawingContext.PushTransform(new MatrixTransform(matrix));

        DrawGrid(drawingContext);
        DrawConnections(drawingContext);

        if (Blocks is not null)
        {
            foreach (var block in Blocks)
                DrawBlock(drawingContext, block);
        }

        drawingContext.Pop();
    }

    private void DrawGrid(DrawingContext dc)
    {
        var left = -_pan.X / _zoom;
        var top = -_pan.Y / _zoom;
        var right = (ActualWidth - _pan.X) / _zoom;
        var bottom = (ActualHeight - _pan.Y) / _zoom;

        var startX = Math.Floor(left / GridSize) * GridSize;
        var startY = Math.Floor(top / GridSize) * GridSize;

        for (var x = startX; x <= right; x += GridSize)
            dc.DrawLine(GridPen, new Point(x, top), new Point(x, bottom));

        for (var y = startY; y <= bottom; y += GridSize)
            dc.DrawLine(GridPen, new Point(left, y), new Point(right, y));
    }

    private void DrawConnections(DrawingContext dc)
    {
        if (Connections is null || Blocks is null || Connections.Count == 0)
            return;

        var lookup = Blocks.ToDictionary(block => block.Id);

        foreach (var connection in Connections)
        {
            if (!lookup.TryGetValue(connection.SourceBlockId, out var source) ||
                !lookup.TryGetValue(connection.TargetBlockId, out var target))
                continue;

            var start = new Point(source.X + BlockWidth, source.Y + BlockHeight / 2);
            var end = new Point(target.X, target.Y + BlockHeight / 2);
            var handle = Math.Max(36, Math.Abs(end.X - start.X) * 0.45);

            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(start, false, false);
                context.BezierTo(
                    new Point(start.X + handle, start.Y),
                    new Point(end.X - handle, end.Y),
                    end,
                    true,
                    false);
            }

            geometry.Freeze();
            dc.DrawGeometry(null, WirePen, geometry);
        }
    }

    private void DrawBlock(DrawingContext dc, BlockNode block)
    {
        var bounds = new Rect(block.X, block.Y, BlockWidth, BlockHeight);
        var outline = ReferenceEquals(block, SelectedBlock) ? MakePen(SelectedBrush, 2) : MakePen(GridPen.Brush, 1);

        dc.DrawRoundedRectangle(BlockBrush, outline, bounds, 8, 8);
        dc.DrawRoundedRectangle(BlockHeaderBrush, null,
            new Rect(block.X, block.Y, BlockWidth, 29), 8, 8);
        dc.DrawRectangle(BlockHeaderBrush, null,
            new Rect(block.X, block.Y + 19, BlockWidth, 10));

        DrawText(dc, block.Name, 12, TextBrush, new Point(block.X + 12, block.Y + 7));
        DrawText(dc, block.Kind.ToString(), 11, MutedTextBrush, new Point(block.X + 12, block.Y + 43));

        dc.DrawEllipse(PortBrush, PortPen, new Point(block.X, block.Y + BlockHeight / 2), 5, 5);
        dc.DrawEllipse(PortBrush, PortPen, new Point(block.X + BlockWidth, block.Y + BlockHeight / 2), 5, 5);
    }

    private void DrawText(DrawingContext dc, string text, double size, Brush brush, Point origin)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            Typeface,
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        dc.DrawText(formatted, origin);
    }

    private Point ToWorld(Point screenPoint)
        => new((screenPoint.X - _pan.X) / _zoom, (screenPoint.Y - _pan.Y) / _zoom);

    private BlockNode? HitTestBlock(Point worldPoint)
    {
        if (Blocks is null)
            return null;

        for (var index = Blocks.Count - 1; index >= 0; index--)
        {
            var block = Blocks[index];
            if (new Rect(block.X, block.Y, BlockWidth, BlockHeight).Contains(worldPoint))
                return block;
        }

        return null;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        var pointer = e.GetPosition(this);
        var world = ToWorld(pointer);
        var block = HitTestBlock(world);

        SetCurrentValue(SelectedBlockProperty, block);

        if (block is not null)
        {
            _draggingBlock = block;
            _dragOffset = new Point(world.X - block.X, world.Y - block.Y);
            CaptureMouse();
        }

        e.Handled = true;
        InvalidateVisual();
        base.OnMouseLeftButtonDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var pointer = e.GetPosition(this);

        if (_isPanning)
        {
            var delta = pointer - _lastPointer;
            _pan += delta;
            _lastPointer = pointer;
            InvalidateVisual();
        }
        else if (_draggingBlock is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            var world = ToWorld(pointer);
            _draggingBlock.X = Math.Round((world.X - _dragOffset.X) / 12) * 12;
            _draggingBlock.Y = Math.Round((world.Y - _dragOffset.Y) / 12) * 12;
            InvalidateVisual();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _draggingBlock = null;
        if (!_isPanning)
            ReleaseMouseCapture();

        base.OnMouseLeftButtonUp(e);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _isPanning = true;
            _lastPointer = e.GetPosition(this);
            CaptureMouse();
            e.Handled = true;
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }

        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var pointer = e.GetPosition(this);
        var worldBeforeZoom = ToWorld(pointer);
        var factor = e.Delta > 0 ? 1.1 : 1 / 1.1;
        _zoom = Math.Clamp(_zoom * factor, 0.35, 2.5);
        _pan = new Vector(
            pointer.X - worldBeforeZoom.X * _zoom,
            pointer.Y - worldBeforeZoom.Y * _zoom);

        InvalidateVisual();
        e.Handled = true;
        base.OnMouseWheel(e);
    }
}
