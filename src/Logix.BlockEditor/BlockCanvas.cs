using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Logix.Core.Models;
using Logix.Core.Definitions;

namespace Logix.BlockEditor;

/// <summary>
/// Lightweight retained-mode block surface. It draws the scene in one visual
/// rather than creating a WPF control for every block and wire.
/// </summary>
public sealed class BlockCanvas : FrameworkElement
{
    private const double GridSize = 24;
    private const double BlockWidth = 172;
    private const double BlockHeight = 96;
    private const double PortRadius = 6;

    private static readonly Brush BackgroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(24, 29, 37)));
    private static readonly Brush GridBrush = Freeze(new SolidColorBrush(Color.FromRgb(42, 49, 60)));
    private static readonly Brush BlockBrush = Freeze(new SolidColorBrush(Color.FromRgb(42, 50, 63)));
    private static readonly Brush BlockHeaderBrush = Freeze(new SolidColorBrush(Color.FromRgb(54, 67, 84)));
    private static readonly Brush SelectedBrush = Freeze(new SolidColorBrush(Color.FromRgb(91, 169, 255)));
    private static readonly Brush TextBrush = Brushes.White;
    private static readonly Brush MutedTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(174, 186, 201)));
    private static readonly Brush PortBrush = Freeze(new SolidColorBrush(Color.FromRgb(113, 190, 255)));
    private static readonly Brush InputPortBrush = Freeze(new SolidColorBrush(Color.FromRgb(91, 201, 151)));
    private static readonly Brush PendingPortBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 190, 92)));
    private static readonly Pen GridPen = MakePen(GridBrush, 1);
    private static readonly Pen WirePen = MakePen(Freeze(new SolidColorBrush(Color.FromRgb(113, 190, 255))), 2);
    private static readonly Pen ActiveWirePen = MakePen(Freeze(new SolidColorBrush(Color.FromRgb(66, 220, 145))), 3);
    private static readonly Pen SelectedWirePen = MakePen(SelectedBrush, 4);
    private static readonly Brush ActiveSignalBrush = Freeze(new SolidColorBrush(Color.FromRgb(66, 220, 145)));
    private static readonly Pen PortPen = MakePen(Freeze(new SolidColorBrush(Color.FromRgb(24, 29, 37))), 1);
    private static readonly Pen PreviewWirePen = MakePen(PendingPortBrush, 2, DashStyles.Dash);
    private static readonly Typeface Typeface = new("Segoe UI");

    private double _zoom = 1;
    private Vector _pan = new(80, 70);
    private BlockNode? _draggingBlock;
    private Point _dragOffset;
    private bool _isPanning;
    private Point _lastPointer;
    private Point _pointerPosition;
    private PortHit? _pendingSource;
    private BlockConnection? _selectedConnection;
    private WireJunction? _draggingJunction;
    private Point _junctionDragOffset;
    private bool _junctionMoved;
    private BlockConnection? _pendingBranchConnection;
    private Guid? _pendingBranchJunctionId;
    private WireDragState? _wireDrag;

    private sealed class WireDragState(
        BlockConnection connection,
        int segmentIndex,
        Point[] originalRoute,
        Point startPointer)
    {
        public BlockConnection Connection { get; } = connection;
        public int SegmentIndex { get; } = segmentIndex;
        public Point[] OriginalRoute { get; } = originalRoute;
        public Point StartPointer { get; } = startPointer;
        public WireJunction? FirstBend { get; set; }
        public WireJunction? SecondBend { get; set; }
    }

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

    public static readonly DependencyProperty JunctionsProperty =
        DependencyProperty.Register(nameof(Junctions), typeof(ObservableCollection<WireJunction>), typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSceneCollectionChanged));

    public ObservableCollection<WireJunction>? Junctions
    {
        get => (ObservableCollection<WireJunction>?)GetValue(JunctionsProperty);
        set => SetValue(JunctionsProperty, value);
    }

    public static readonly DependencyProperty BlockVisualRevisionProperty =
        DependencyProperty.Register(
            nameof(BlockVisualRevision),
            typeof(int),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(0, OnSimulationValuesChanged));

    public int BlockVisualRevision
    {
        get => (int)GetValue(BlockVisualRevisionProperty);
        set => SetValue(BlockVisualRevisionProperty, value);
    }

    public static readonly DependencyProperty SimulationValuesProperty =
        DependencyProperty.Register(
            nameof(SimulationValues),
            typeof(IReadOnlyDictionary<(Guid BlockId, string PortId), bool>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));

    public static readonly DependencyProperty CounterValuesProperty =
        DependencyProperty.Register(
            nameof(CounterValues),
            typeof(IReadOnlyDictionary<Guid, long>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));

    public static readonly DependencyProperty NumericValuesProperty =
        DependencyProperty.Register(
            nameof(NumericValues),
            typeof(IReadOnlyDictionary<(Guid BlockId, string PortId), double>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));

    public static readonly DependencyProperty IntegerValuesProperty =
        DependencyProperty.Register(
            nameof(IntegerValues),
            typeof(IReadOnlyDictionary<(Guid BlockId, string PortId), long>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));

    public static readonly DependencyProperty IntegerOutputValuesProperty =
        DependencyProperty.Register(
            nameof(IntegerOutputValues),
            typeof(IReadOnlyDictionary<Guid, long>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));

    public static readonly DependencyProperty NumericOutputValuesProperty =
        DependencyProperty.Register(
            nameof(NumericOutputValues),
            typeof(IReadOnlyDictionary<Guid, double>),
            typeof(BlockCanvas),
            new FrameworkPropertyMetadata(null, OnSimulationValuesChanged));


    public IReadOnlyDictionary<(Guid BlockId, string PortId), bool>? SimulationValues
    {
        get => (IReadOnlyDictionary<(Guid BlockId, string PortId), bool>?)GetValue(SimulationValuesProperty);
        set => SetValue(SimulationValuesProperty, value);
    }

    public IReadOnlyDictionary<Guid, long>? CounterValues
    {
        get => (IReadOnlyDictionary<Guid, long>?)GetValue(CounterValuesProperty);
        set => SetValue(CounterValuesProperty, value);
    }

    public IReadOnlyDictionary<(Guid BlockId, string PortId), double>? NumericValues
    {
        get => (IReadOnlyDictionary<(Guid BlockId, string PortId), double>?)GetValue(NumericValuesProperty);
        set => SetValue(NumericValuesProperty, value);
    }

    public IReadOnlyDictionary<Guid, double>? NumericOutputValues
    {
        get => (IReadOnlyDictionary<Guid, double>?)GetValue(NumericOutputValuesProperty);
        set => SetValue(NumericOutputValuesProperty, value);
    }

    public IReadOnlyDictionary<(Guid BlockId, string PortId), long>? IntegerValues
    {
        get => (IReadOnlyDictionary<(Guid BlockId, string PortId), long>?)GetValue(IntegerValuesProperty);
        set => SetValue(IntegerValuesProperty, value);
    }

    public IReadOnlyDictionary<Guid, long>? IntegerOutputValues
    {
        get => (IReadOnlyDictionary<Guid, long>?)GetValue(IntegerOutputValuesProperty);
        set => SetValue(IntegerOutputValuesProperty, value);
    }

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

    private static Pen MakePen(Brush brush, double thickness, DashStyle? dashStyle = null)
    {
        var pen = new Pen(brush, thickness);
        if (dashStyle is not null)
            pen.DashStyle = dashStyle;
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

    private static void OnSimulationValuesChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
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
        DrawJunctions(drawingContext);

        if (_pendingSource is { } pending)
            DrawWire(drawingContext, pending.Position, ToWorld(_pointerPosition), PreviewWirePen);
        else if (_pendingBranchConnection is not null && _pendingBranchJunctionId is { } branchId &&
                 Junctions?.FirstOrDefault(node => node.Id == branchId) is { } branchNode)
            DrawWire(drawingContext, new Point(branchNode.X, branchNode.Y),
                ToWorld(_pointerPosition), PreviewWirePen);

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
        var segments = new Dictionary<(long X1, long Y1, long X2, long Y2), (Point Start, Point End, Pen Pen, int Priority)>();

        foreach (var connection in Connections)
        {
            if (!lookup.TryGetValue(connection.SourceBlockId, out var source) ||
                !lookup.TryGetValue(connection.TargetBlockId, out var target))
                continue;

            var start = GetPortPosition(source, connection.SourcePort, isOutput: true);
            var end = GetPortPosition(target, connection.TargetPort, isOutput: false);
            var isHigh = SimulationValues is not null &&
                         SimulationValues.TryGetValue((source.Id, connection.SourcePort), out var value) && value;
            var priority = ReferenceEquals(connection, _selectedConnection) ? 2 : isHigh ? 1 : 0;
            var pen = priority == 2 ? SelectedWirePen : priority == 1 ? ActiveWirePen : WirePen;
            var route = GetConnectionRoute(connection, start, end, Connections.IndexOf(connection));

            for (var index = 1; index < route.Length; index++)
            {
                var first = route[index - 1];
                var second = route[index];
                var firstKey = ((long)Math.Round(first.X * 10), (long)Math.Round(first.Y * 10));
                var secondKey = ((long)Math.Round(second.X * 10), (long)Math.Round(second.Y * 10));
                var key = firstKey.CompareTo(secondKey) <= 0
                    ? (firstKey.Item1, firstKey.Item2, secondKey.Item1, secondKey.Item2)
                    : (secondKey.Item1, secondKey.Item2, firstKey.Item1, firstKey.Item2);

                if (!segments.TryGetValue(key, out var existing) || priority > existing.Priority)
                    segments[key] = (first, second, pen, priority);
            }
        }

        foreach (var segment in segments.Values)
            dc.DrawLine(segment.Pen, segment.Start, segment.End);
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

        var isProjectTagBlock = block.Kind is
            BlockKind.BooleanTagRead or BlockKind.BooleanTagWrite or
            BlockKind.IntegerTagRead or BlockKind.IntegerTagWrite or
            BlockKind.RealTagRead or BlockKind.RealTagWrite;
        var headerText = isProjectTagBlock && !string.IsNullOrWhiteSpace(block.ReferencedTagName)
            ? block.ReferencedTagName
            : string.IsNullOrWhiteSpace(block.TagName) ? block.Name : block.TagName;
        DrawText(dc, headerText, 12, TextBrush, new Point(block.X + 12, block.Y + 7));
        DrawText(dc, block.Kind.ToString(), 11, MutedTextBrush, new Point(block.X + 12, block.Y + 47));

        if (block.Kind == BlockKind.RealOutput && NumericOutputValues is not null &&
            NumericOutputValues.TryGetValue(block.Id, out var realOutput))
        {
            DrawText(dc, realOutput.ToString("G6", CultureInfo.InvariantCulture), 10,
                ActiveSignalBrush, new Point(block.X + 12, block.Y + 69));
        }
        else if ((block.Kind is BlockKind.RealInput or BlockKind.RealConstant or BlockKind.Add or BlockKind.Subtract or
                  BlockKind.Multiply or BlockKind.Divide) &&
                 NumericValues is not null &&
                 NumericValues.TryGetValue((block.Id, "out"), out var numericValue))
        {
            DrawText(dc, numericValue.ToString("G6", CultureInfo.InvariantCulture), 10,
                ActiveSignalBrush, new Point(block.X + 12, block.Y + 69));
        }
        else if (block.Kind == BlockKind.IntegerOutput && IntegerOutputValues is not null &&
            IntegerOutputValues.TryGetValue(block.Id, out var integerOutput))
        {
            DrawText(dc, integerOutput.ToString(CultureInfo.InvariantCulture), 10,
                ActiveSignalBrush, new Point(block.X + 12, block.Y + 69));
        }
        else if ((block.Kind is BlockKind.IntegerInput or BlockKind.IntegerConstant or BlockKind.IntegerAdd or
                  BlockKind.IntegerSubtract or BlockKind.IntegerMultiply or BlockKind.IntegerDivide) &&
                 IntegerValues is not null &&
                 IntegerValues.TryGetValue((block.Id, "out"), out var integerValue))
        {
            DrawText(dc, integerValue.ToString(CultureInfo.InvariantCulture), 10,
                ActiveSignalBrush, new Point(block.X + 12, block.Y + 69));
        }
        else if (block.Kind == BlockKind.Counter && CounterValues is not null &&
            CounterValues.TryGetValue(block.Id, out var count))
        {
            DrawText(dc, $"COUNT {count}", 9, ActiveSignalBrush,
                new Point(block.X + 12, block.Y + 69));
            if (SimulationValues is not null &&
                SimulationValues.TryGetValue((block.Id, "out"), out var counterOutput))
                dc.DrawEllipse(counterOutput ? ActiveSignalBrush : MutedTextBrush, null,
                    new Point(block.X + BlockWidth - 15, block.Y + 45), 5, 5);
        }
        else if (SimulationValues is not null)
        {
            var signalPort = block.Kind == BlockKind.Output ? "in" : "out";
            if (SimulationValues.TryGetValue((block.Id, signalPort), out var signal))
            {
                dc.DrawEllipse(signal ? ActiveSignalBrush : MutedTextBrush, null,
                    new Point(block.X + BlockWidth - 15, block.Y + 45), 5, 5);
                DrawText(dc, signal ? "HIGH" : "LOW", 9,
                    signal ? ActiveSignalBrush : MutedTextBrush,
                    new Point(block.X + 12, block.Y + 69));
            }
        }

        foreach (var port in GetInputPorts(block.Kind))
            DrawPort(dc, GetPortPosition(block, port, isOutput: false), InputPortBrush);

        foreach (var port in GetOutputPorts(block.Kind))
            DrawPort(dc, GetPortPosition(block, port, isOutput: true), PortBrush);
    }

    private static Point[] GetWireRoute(Point start, Point end, double laneOffset = 0)
    {
        var direction = end.X >= start.X ? 1.0 : -1.0;
        var horizontalDistance = Math.Abs(end.X - start.X);
        var stub = Math.Min(36, Math.Max(12, horizontalDistance * 0.25));
        var middleX = (start.X + end.X) / 2 + laneOffset;
        return
        [
            start,
            new Point(start.X + direction * stub, start.Y),
            new Point(middleX, start.Y),
            new Point(middleX, end.Y),
            new Point(end.X - direction * stub, end.Y),
            end
        ];
    }

    private static void DrawWire(DrawingContext dc, Point start, Point end, Pen pen, double laneOffset = 0)
        => DrawWireRoute(dc, GetWireRoute(start, end, laneOffset), pen);

    private static void DrawWireRoute(DrawingContext dc, Point[] points, Pen pen)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], false, false);
            context.PolyLineTo(points.Skip(1).ToArray(), true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static void DrawPort(DrawingContext dc, Point position, Brush brush)
        => dc.DrawEllipse(brush, PortPen, position, PortRadius, PortRadius);

    private void DrawJunctions(DrawingContext dc)
    {
        if (Junctions is null) return;
        var selectedBends = _selectedConnection?.JunctionIds.ToHashSet() ?? [];
        foreach (var junction in Junctions.DistinctBy(item => item.Id))
        {
            var position = new Point(junction.X, junction.Y);
            if (junction.IsConnectionPoint)
            {
                dc.DrawEllipse(SelectedBrush, PortPen, position, 5.5, 5.5);
                dc.DrawEllipse(Brushes.White, null, position, 1.5, 1.5);
            }
            else if (selectedBends.Contains(junction.Id))
            {
                dc.DrawRectangle(BlockHeaderBrush, PortPen,
                    new Rect(junction.X - 3.5, junction.Y - 3.5, 7, 7));
            }
        }
    }

    private Point[] GetConnectionRoute(BlockConnection connection, Point start, Point end, int laneIndex)
    {
        var points = new List<Point> { start };
        if (Junctions is not null)
            foreach (var id in connection.JunctionIds)
            {
                var node = Junctions.FirstOrDefault(item => item.Id == id);
                if (node is not null) points.Add(new Point(node.X, node.Y));
            }
        points.Add(end);
        return points.Count == 2
            ? GetWireRoute(start, end, (laneIndex - ((Connections?.Count ?? 1) - 1) / 2.0) * 14)
            : points.ToArray();
    }

    private WireJunction? HitTestJunction(Point point)
        => Junctions?.LastOrDefault(node => (new Point(node.X, node.Y) - point).Length <= 10);

    private static IReadOnlyList<string> GetInputPorts(BlockKind kind) =>
        BlockDefinitionCatalog.Get(kind).Inputs.Select(port => port.Id).ToArray();

    private static IReadOnlyList<string> GetOutputPorts(BlockKind kind) =>
        BlockDefinitionCatalog.Get(kind).Outputs.Select(port => port.Id).ToArray();

    private static Point GetPortPosition(BlockNode block, string port, bool isOutput)
    {
        var ports = isOutput ? GetOutputPorts(block.Kind) : GetInputPorts(block.Kind);
        var index = 0;
        for (var i = 0; i < ports.Count; i++)
            if (ports[i] == port) { index = i; break; }

        var count = Math.Max(1, ports.Count);
        var y = block.Y + BlockHeight * (index + 1) / (count + 1);
        return new Point(isOutput ? block.X + BlockWidth : block.X, y);
    }

    private PortHit? HitTestPort(Point worldPoint)
    {
        if (Blocks is null) return null;
        for (var i = Blocks.Count - 1; i >= 0; i--)
        {
            var block = Blocks[i];
            foreach (var port in GetOutputPorts(block.Kind))
            {
                var position = GetPortPosition(block, port, true);
                if ((position - worldPoint).Length <= PortRadius + 5)
                    return new PortHit(block, port, true, position);
            }
            foreach (var port in GetInputPorts(block.Kind))
            {
                var position = GetPortPosition(block, port, false);
                if ((position - worldPoint).Length <= PortRadius + 5)
                    return new PortHit(block, port, false, position);
            }
        }
        return null;
    }

    private void HandlePortClick(PortHit hit)
    {
        if (hit.IsOutput)
        {
            _pendingBranchConnection = null;
            _pendingBranchJunctionId = null;
            _pendingSource = hit;
            SelectedBlock = hit.Block;
            return;
        }

        if (Connections is null) return;

        BlockConnection? connection;
        if (_pendingBranchConnection is not null && _pendingBranchJunctionId is { } branchId)
        {
            var branch = _pendingBranchConnection;
            connection = new BlockConnection
            {
                SourceBlockId = branch.SourceBlockId,
                SourcePort = branch.SourcePort,
                TargetBlockId = hit.Block.Id,
                TargetPort = hit.Port,
                JunctionIds = branch.JunctionIds.TakeWhile(id => id != branchId).Append(branchId).ToList()
            };
        }
        else if (_pendingSource is { } source && source.Block.Id != hit.Block.Id)
        {
            connection = new BlockConnection
            {
                SourceBlockId = source.Block.Id,
                SourcePort = source.Port,
                TargetBlockId = hit.Block.Id,
                TargetPort = hit.Port
            };
        }
        else return;

        // Each input accepts one source. A new connection replaces the old one.
        foreach (var old in Connections.Where(c =>
                     c.TargetBlockId == hit.Block.Id && c.TargetPort == hit.Port).ToArray())
            Connections.Remove(old);

        Connections.Add(connection);
        _selectedConnection = connection;

        SelectedBlock = hit.Block;
        _pendingSource = null;
        _pendingBranchConnection = null;
        _pendingBranchJunctionId = null;
    }

    private readonly record struct PortHit(BlockNode Block, string Port, bool IsOutput, Point Position);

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

    /// <summary>
    /// Arranges blocks from left to right according to their data-flow dependencies.
    /// Returns false without changing positions when the graph contains a cycle.
    /// </summary>
    public bool AutoLayout()
    {
        if (Blocks is null || Blocks.Count == 0)
            return true;

        var blocks = Blocks.ToArray();
        var blockIds = blocks.Select(block => block.Id).ToHashSet();
        var outgoing = blocks.ToDictionary(block => block.Id, _ => new List<Guid>());
        var incoming = blocks.ToDictionary(block => block.Id, _ => new List<Guid>());
        var inDegree = blocks.ToDictionary(block => block.Id, _ => 0);

        if (Connections is not null)
        {
            foreach (var connection in Connections)
            {
                if (!blockIds.Contains(connection.SourceBlockId) ||
                    !blockIds.Contains(connection.TargetBlockId))
                    continue;

                outgoing[connection.SourceBlockId].Add(connection.TargetBlockId);
                incoming[connection.TargetBlockId].Add(connection.SourceBlockId);
                inDegree[connection.TargetBlockId]++;
            }
        }

        var ready = new Queue<Guid>(blocks
            .Where(block => inDegree[block.Id] == 0)
            .OrderBy(block => block.X)
            .ThenBy(block => block.Y)
            .Select(block => block.Id));
        var layers = blocks.ToDictionary(block => block.Id, _ => 0);
        var ordered = new List<Guid>(blocks.Length);

        while (ready.Count > 0)
        {
            var current = ready.Dequeue();
            ordered.Add(current);

            foreach (var target in outgoing[current])
            {
                layers[target] = Math.Max(layers[target], layers[current] + 1);
                inDegree[target]--;
                if (inDegree[target] == 0)
                    ready.Enqueue(target);
            }
        }

        // Do not partially rearrange a graph that cannot be topologically ordered.
        if (ordered.Count != blocks.Length)
            return false;

        var byId = blocks.ToDictionary(block => block.Id);
        var rowById = new Dictionary<Guid, int>();
        var columnSpacing = 300.0;
        var rowSpacing = 148.0;
        var originX = 80.0;
        var originY = 70.0;
        var maxLayer = layers.Values.Max();

        for (var layer = 0; layer <= maxLayer; layer++)
        {
            var layerBlocks = blocks.Where(block => layers[block.Id] == layer);
            var arranged = layer == 0
                ? layerBlocks.OrderBy(block => block.Y).ThenBy(block => block.X).ToList()
                : layerBlocks
                    .OrderBy(block =>
                    {
                        var predecessors = incoming[block.Id];
                        return predecessors.Count == 0
                            ? block.Y
                            : predecessors.Average(id => rowById[id]);
                    })
                    .ThenBy(block => block.Y)
                    .ThenBy(block => block.X)
                    .ToList();

            for (var row = 0; row < arranged.Count; row++)
            {
                var block = arranged[row];
                block.X = originX + layer * columnSpacing;
                block.Y = originY + row * rowSpacing;
                rowById[block.Id] = row;
            }
        }

        InvalidateVisual();
        return true;
    }

    public void ZoomIn() => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), 1.15);

    public void ZoomOut() => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), 1 / 1.15);

    public void ResetView()
    {
        _zoom = 1;
        _pan = new Vector(80, 70);
        InvalidateVisual();
    }

    private void ZoomAt(Point pointer, double factor)
    {
        var worldBeforeZoom = ToWorld(pointer);
        _zoom = Math.Clamp(_zoom * factor, 0.35, 2.5);
        _pan = new Vector(pointer.X - worldBeforeZoom.X * _zoom,
            pointer.Y - worldBeforeZoom.Y * _zoom);
        InvalidateVisual();
    }

    private (BlockConnection Connection, int SegmentIndex, Point[] Route)? HitTestWireSegment(Point worldPoint)
    {
        if (Connections is null || Blocks is null)
            return null;

        var lookup = Blocks.ToDictionary(block => block.Id);
        (BlockConnection Connection, int SegmentIndex, Point[] Route)? nearest = null;
        var nearestDistance = 10.0;

        foreach (var connection in Connections)
        {
            if (!lookup.TryGetValue(connection.SourceBlockId, out var source) ||
                !lookup.TryGetValue(connection.TargetBlockId, out var target))
                continue;

            var start = GetPortPosition(source, connection.SourcePort, true);
            var end = GetPortPosition(target, connection.TargetPort, false);
            var route = GetConnectionRoute(connection, start, end, Connections.IndexOf(connection));
            for (var segment = 0; segment < route.Length - 1; segment++)
            {
                var distance = DistanceToSegment(worldPoint, route[segment], route[segment + 1]);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = (connection, segment, route);
                }
            }
        }

        return nearest;
    }

    private BlockConnection? HitTestConnection(Point worldPoint)
        => HitTestWireSegment(worldPoint)?.Connection;

    private Point[] MaterializeRoute(BlockConnection connection, Point[] route)
    {
        if (connection.JunctionIds.Count > 0 || Junctions is null)
            return route;

        foreach (var point in route.Skip(1).SkipLast(1))
        {
            var bend = new WireJunction
            {
                X = point.X,
                Y = point.Y,
                IsConnectionPoint = false
            };
            Junctions.Add(bend);
            connection.JunctionIds.Add(bend.Id);
        }

        return route;
    }

    private void BeginWireSegmentDrag(
        (BlockConnection Connection, int SegmentIndex, Point[] Route) hit,
        Point pointer)
    {
        if (Junctions is null)
            return;

        _wireDrag = new WireDragState(hit.Connection, hit.SegmentIndex, hit.Route, pointer);
        _selectedConnection = hit.Connection;
        CaptureMouse();
        InvalidateVisual();
    }

    private void UpdateWireSegmentDrag(Point pointer)
    {
        if (_wireDrag is not { } drag || Junctions is null)
            return;

        if ((pointer - drag.StartPointer).Length < 4)
            return;

        if (drag.FirstBend is null || drag.SecondBend is null)
        {
            var route = MaterializeRoute(drag.Connection, drag.OriginalRoute);
            var first = route[drag.SegmentIndex];
            var second = route[drag.SegmentIndex + 1];
            drag.FirstBend = new WireJunction { X = first.X, Y = first.Y, IsConnectionPoint = false };
            drag.SecondBend = new WireJunction { X = second.X, Y = second.Y, IsConnectionPoint = false };
            Junctions.Add(drag.FirstBend);
            Junctions.Add(drag.SecondBend);
            drag.Connection.JunctionIds.Insert(drag.SegmentIndex, drag.FirstBend.Id);
            drag.Connection.JunctionIds.Insert(drag.SegmentIndex + 1, drag.SecondBend.Id);
        }

        var world = ToWorld(pointer);
        var firstPoint = drag.OriginalRoute[drag.SegmentIndex];
        var secondPoint = drag.OriginalRoute[drag.SegmentIndex + 1];
        var isHorizontal = Math.Abs(secondPoint.X - firstPoint.X) >=
                           Math.Abs(secondPoint.Y - firstPoint.Y);

        if (isHorizontal)
        {
            var y = Math.Round(world.Y / 12) * 12;
            drag.FirstBend.Y = y;
            drag.SecondBend.Y = y;
        }
        else
        {
            var x = Math.Round(world.X / 12) * 12;
            drag.FirstBend.X = x;
            drag.SecondBend.X = x;
        }

        InvalidateVisual();
    }

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared;
        if (lengthSquared < 0.0001)
            return (point - start).Length;

        var t = Math.Clamp(Vector.Multiply(point - start, segment) / lengthSquared, 0, 1);
        return (point - (start + t * segment)).Length;
    }

    private static Point ProjectOntoSegment(Point point, Point start, Point end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared;
        if (lengthSquared < 0.0001)
            return start;

        var t = Math.Clamp(Vector.Multiply(point - start, segment) / lengthSquared, 0, 1);
        return start + t * segment;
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

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        var world = ToWorld(e.GetPosition(this));
        var connection = HitTestConnection(world);
        if (connection is not null && Connections is not null)
        {
            Connections.Remove(connection);
            if (ReferenceEquals(_selectedConnection, connection))
                _selectedConnection = null;
            e.Handled = true;
            InvalidateVisual();
        }

        base.OnMouseRightButtonDown(e);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        var pointer = e.GetPosition(this);
        var world = ToWorld(pointer);
        var port = HitTestPort(world);

        if (port is { } hit)
        {
            HandlePortClick(hit);
            e.Handled = true;
            InvalidateVisual();
            base.OnMouseLeftButtonDown(e);
            return;
        }

        var junction = HitTestJunction(world);
        if (junction is not null)
        {
            _draggingJunction = junction;
            _junctionMoved = false;
            _junctionDragOffset = new Point(world.X - junction.X, world.Y - junction.Y);
            CaptureMouse();
            e.Handled = true;
            InvalidateVisual();
            base.OnMouseLeftButtonDown(e);
            return;
        }

        var block = HitTestBlock(world);
        var wireHit = block is null ? HitTestWireSegment(world) : null;
        var wire = wireHit?.Connection;
        if (e.ClickCount == 2 && wireHit is { } wireSegmentHit && Junctions is not null)
        {
            var route = MaterializeRoute(wireSegmentHit.Connection, wireSegmentHit.Route);
            var first = route[wireSegmentHit.SegmentIndex];
            var second = route[wireSegmentHit.SegmentIndex + 1];
            var projected = ProjectOntoSegment(world, first, second);
            var node = new WireJunction
            {
                X = projected.X,
                Y = projected.Y,
                IsConnectionPoint = true
            };
            Junctions.Add(node);
            wireSegmentHit.Connection.JunctionIds.Insert(wireSegmentHit.SegmentIndex, node.Id);
            _selectedConnection = wireSegmentHit.Connection;
            InvalidateVisual();
            e.Handled = true;
            base.OnMouseLeftButtonDown(e);
            return;
        }
        _selectedConnection = wire;
        SetCurrentValue(SelectedBlockProperty, block);
        if (block is null)
        {
            _pendingSource = null;
            _pendingBranchConnection = null;
            _pendingBranchJunctionId = null;
        }

        if (wire is not null)
        {
            if (wireHit is { } selectedWireHit)
                BeginWireSegmentDrag(selectedWireHit, pointer);
            e.Handled = true;
            InvalidateVisual();
            base.OnMouseLeftButtonDown(e);
            return;
        }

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
        _pointerPosition = pointer;

        if (_isPanning)
        {
            var delta = pointer - _lastPointer;
            _pan += delta;
            _lastPointer = pointer;
            InvalidateVisual();
        }
        else if (_draggingJunction is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            var world = ToWorld(pointer);
            _draggingJunction.X = Math.Round((world.X - _junctionDragOffset.X) / 12) * 12;
            _draggingJunction.Y = Math.Round((world.Y - _junctionDragOffset.Y) / 12) * 12;
            _junctionMoved = true;
            InvalidateVisual();
        }
        else if (_wireDrag is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateWireSegmentDrag(pointer);
        }
        else if (_draggingBlock is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            var world = ToWorld(pointer);
            _draggingBlock.X = Math.Round((world.X - _dragOffset.X) / 12) * 12;
            _draggingBlock.Y = Math.Round((world.Y - _dragOffset.Y) / 12) * 12;
            InvalidateVisual();
        }
        else if (_pendingSource is not null)
        {
            InvalidateVisual();
        }

        base.OnMouseMove(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Delete or Key.Back && _selectedConnection is not null && Connections is not null)
        {
            Connections.Remove(_selectedConnection);
            _selectedConnection = null;
            InvalidateVisual();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && (_pendingSource is not null || _pendingBranchConnection is not null))
        {
            _pendingSource = null;
            _pendingBranchConnection = null;
            _pendingBranchJunctionId = null;
            InvalidateVisual();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _draggingBlock = null;
        if (_draggingJunction is not null && !_junctionMoved && Connections is not null)
        {
            _pendingBranchConnection = Connections.FirstOrDefault(item => item.JunctionIds.Contains(_draggingJunction.Id));
            _pendingBranchJunctionId = _pendingBranchConnection is null ? null : _draggingJunction.Id;
            _pendingSource = null;
        }
        if (_draggingJunction is not null && !_junctionMoved)
            _draggingJunction.IsConnectionPoint = true;

        _draggingJunction = null;
        _wireDrag = null;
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
        ZoomAt(pointer, e.Delta > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
        base.OnMouseWheel(e);
    }
}