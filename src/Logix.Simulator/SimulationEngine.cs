using Logix.Core.Models;
using Logix.Core.Validation;

namespace Logix.Simulator;

/// <summary>
/// Executes combinational Boolean blocks and, when supplied with a runtime
/// context, stateful blocks during a deterministic scan.
/// </summary>
public sealed class SimulationEngine
{
    private readonly ProjectValidator _validator = new();

    /// <summary>Executes only stateless logic. Stateful blocks require a scan context.</summary>
    public SimulationResult Execute(
        BlockProject project,
        IReadOnlyDictionary<Guid, bool>? digitalInputs = null,
        IReadOnlyDictionary<Guid, double>? realInputs = null,
        IReadOnlyDictionary<Guid, long>? integerInputs = null) =>
        ExecuteCore(project, digitalInputs, realInputs, integerInputs, null, TimeSpan.Zero);

    internal SimulationResult ExecuteScan(
        BlockProject project,
        IReadOnlyDictionary<Guid, bool> digitalInputs,
        IReadOnlyDictionary<Guid, double> realInputs,
        IReadOnlyDictionary<Guid, long> integerInputs,
        BlockRuntimeStateStore runtimeStates,
        TimeSpan elapsedSincePreviousScan) =>
        ExecuteCore(project, digitalInputs, realInputs, integerInputs, runtimeStates, elapsedSincePreviousScan);

    private SimulationResult ExecuteCore(
        BlockProject project,
        IReadOnlyDictionary<Guid, bool>? digitalInputs,
        IReadOnlyDictionary<Guid, double>? realInputs,
        IReadOnlyDictionary<Guid, long>? integerInputs,
        BlockRuntimeStateStore? runtimeStates,
        TimeSpan elapsedSincePreviousScan)
    {
        ArgumentNullException.ThrowIfNull(project);
        digitalInputs ??= new Dictionary<Guid, bool>();
        realInputs ??= new Dictionary<Guid, double>();
        integerInputs ??= new Dictionary<Guid, long>();

        var validationIssues = _validator.Validate(project);
        var errors = validationIssues
            .Where(issue => issue.Severity == ValidationSeverity.Error)
            .Select(issue => $"{issue.Code}: {issue.Message}")
            .ToList();

        if (errors.Count > 0)
            return Failed(errors);

        // Reject unsupported stateful blocks before execution so a failed scan
        // cannot partially mutate another block's runtime state.
        if (runtimeStates is null && project.Blocks.Any(block =>
                block.Kind is BlockKind.TimerOnDelay or BlockKind.Counter))
            return Failed(["SIM001: Stateful blocks require scan-cycle execution."]);

        var blocks = project.Blocks.ToDictionary(block => block.Id);
        var orderResult = BuildExecutionOrder(project);
        if (orderResult.Error is not null)
            return Failed([orderResult.Error]);

        var values = new Dictionary<(Guid BlockId, string PortId), bool>();
        var outputValues = new Dictionary<Guid, bool>();
        var counterValues = new Dictionary<Guid, long>();
        var numericValues = new Dictionary<(Guid BlockId, string PortId), double>();
        var numericOutputValues = new Dictionary<Guid, double>();
        var integerValues = new Dictionary<(Guid BlockId, string PortId), long>();
        var integerOutputValues = new Dictionary<Guid, long>();

        // Evaluate the independent Real data-flow graph before stateful Boolean
        // blocks. A numeric runtime error therefore cannot partially mutate TON/CTU state.
        foreach (var blockId in orderResult.Order!)
        {
            var block = blocks[blockId];
            double ReadNumericInput(string portId)
            {
                var connection = project.Connections.FirstOrDefault(item =>
                    item.TargetBlockId == block.Id && item.TargetPort == portId);
                return connection is not null &&
                       numericValues.TryGetValue((connection.SourceBlockId, connection.SourcePort), out var value)
                    ? value
                    : 0d;
            }

            if (block.Kind == BlockKind.RealInput)
            {
                var inputValue = realInputs.TryGetValue(block.Id, out var suppliedValue) ? suppliedValue : 0d;
                if (!double.IsFinite(inputValue))
                    return Failed(["NUM001: Real input must be a finite number."]);
                numericValues[(block.Id, "out")] = inputValue;
            }

            double? numericOutput = block.Kind switch
            {
                BlockKind.RealConstant => block.NumericValue,
                BlockKind.Add => ReadNumericInput("in1") + ReadNumericInput("in2"),
                BlockKind.Subtract => ReadNumericInput("in1") - ReadNumericInput("in2"),
                BlockKind.Multiply => ReadNumericInput("in1") * ReadNumericInput("in2"),
                BlockKind.Divide => ReadNumericInput("in2") == 0d
                    ? null
                    : ReadNumericInput("in1") / ReadNumericInput("in2"),
                _ => null
            };

            if (block.Kind == BlockKind.Divide && numericOutput is null)
                return Failed(["NUM002: Division by zero."]);

            if (numericOutput is { } value)
            {
                if (!double.IsFinite(value))
                    return Failed(["NUM003: Numeric operation produced a non-finite result."]);
                numericValues[(block.Id, "out")] = value;
            }

            if (block.Kind == BlockKind.RealOutput)
            {
                var input = ReadNumericInput("in");
                numericOutputValues[block.Id] = input;
                numericValues[(block.Id, "in")] = input;
            }

            long ReadIntegerInput(string portId)
            {
                var connection = project.Connections.FirstOrDefault(item =>
                    item.TargetBlockId == block.Id && item.TargetPort == portId);
                return connection is not null &&
                       integerValues.TryGetValue((connection.SourceBlockId, connection.SourcePort), out var value)
                    ? value
                    : 0L;
            }

            try
            {
                long? integerOutput = block.Kind switch
                {
                    BlockKind.IntegerInput => integerInputs.TryGetValue(block.Id, out var suppliedInteger) ? suppliedInteger : 0L,
                    BlockKind.IntegerConstant => block.IntegerValue,
                    BlockKind.IntegerAdd => checked(ReadIntegerInput("in1") + ReadIntegerInput("in2")),
                    BlockKind.IntegerSubtract => checked(ReadIntegerInput("in1") - ReadIntegerInput("in2")),
                    BlockKind.IntegerMultiply => checked(ReadIntegerInput("in1") * ReadIntegerInput("in2")),
                    BlockKind.IntegerDivide => ReadIntegerInput("in2") == 0
                        ? null
                        : checked(ReadIntegerInput("in1") / ReadIntegerInput("in2")),
                    _ => null
                };

                if (block.Kind == BlockKind.IntegerDivide && integerOutput is null)
                    return Failed(["INT002: Integer division by zero."]);

                if (integerOutput is { } integerValue)
                    integerValues[(block.Id, "out")] = integerValue;
            }
            catch (OverflowException)
            {
                return Failed(["INT003: Integer arithmetic overflow."]);
            }

            if (block.Kind == BlockKind.IntegerOutput)
            {
                integerOutputValues[block.Id] = ReadIntegerInput("in");
                integerValues[(block.Id, "in")] = integerOutputValues[block.Id];
            }

            bool? integerComparisonOutput = block.Kind switch
            {
                BlockKind.IntegerGreaterThan => ReadIntegerInput("in1") > ReadIntegerInput("in2"),
                BlockKind.IntegerGreaterOrEqual => ReadIntegerInput("in1") >= ReadIntegerInput("in2"),
                BlockKind.IntegerLessThan => ReadIntegerInput("in1") < ReadIntegerInput("in2"),
                BlockKind.IntegerLessOrEqual => ReadIntegerInput("in1") <= ReadIntegerInput("in2"),
                BlockKind.IntegerEqual => ReadIntegerInput("in1") == ReadIntegerInput("in2"),
                BlockKind.IntegerNotEqual => ReadIntegerInput("in1") != ReadIntegerInput("in2"),
                _ => null
            };

            if (integerComparisonOutput is { } integerBooleanValue)
                values[(block.Id, "out")] = integerBooleanValue;

            bool? comparisonOutput = block.Kind switch
            {
                BlockKind.GreaterThan => ReadNumericInput("in1") > ReadNumericInput("in2"),
                BlockKind.GreaterOrEqual => ReadNumericInput("in1") >= ReadNumericInput("in2"),
                BlockKind.LessThan => ReadNumericInput("in1") < ReadNumericInput("in2"),
                BlockKind.LessOrEqual => ReadNumericInput("in1") <= ReadNumericInput("in2"),
                BlockKind.Equal => ReadNumericInput("in1") == ReadNumericInput("in2"),
                BlockKind.NotEqual => ReadNumericInput("in1") != ReadNumericInput("in2"),
                _ => null
            };

            if (comparisonOutput is { } booleanValue)
                values[(block.Id, "out")] = booleanValue;
        }

        foreach (var blockId in orderResult.Order!)
        {
            var block = blocks[blockId];
            bool ReadInput(string portId)
            {
                var connection = project.Connections.FirstOrDefault(item =>
                    item.TargetBlockId == block.Id && item.TargetPort == portId);

                return connection is not null &&
                       values.TryGetValue((connection.SourceBlockId, connection.SourcePort), out var value) &&
                       value;
            }

            if (block.Kind is BlockKind.RealInput or BlockKind.IntegerInput or
                BlockKind.RealConstant or BlockKind.RealOutput or
                BlockKind.Add or BlockKind.Subtract or BlockKind.Multiply or BlockKind.Divide or
                BlockKind.GreaterThan or BlockKind.GreaterOrEqual or BlockKind.LessThan or
                BlockKind.LessOrEqual or BlockKind.Equal or BlockKind.NotEqual or
                BlockKind.IntegerConstant or BlockKind.IntegerOutput or BlockKind.IntegerAdd or
                BlockKind.IntegerSubtract or BlockKind.IntegerMultiply or BlockKind.IntegerDivide or
                BlockKind.IntegerGreaterThan or BlockKind.IntegerGreaterOrEqual or
                BlockKind.IntegerLessThan or BlockKind.IntegerLessOrEqual or
                BlockKind.IntegerEqual or BlockKind.IntegerNotEqual)
                continue;

            bool output;
            switch (block.Kind)
            {
                case BlockKind.Input:
                    output = digitalInputs.TryGetValue(block.Id, out var input) && input;
                    break;
                case BlockKind.Output:
                    output = ReadInput("in");
                    outputValues[block.Id] = output;
                    values[(block.Id, "in")] = output;
                    continue;
                case BlockKind.And:
                    output = ReadInput("in1") && ReadInput("in2");
                    break;
                case BlockKind.Or:
                    output = ReadInput("in1") || ReadInput("in2");
                    break;
                case BlockKind.Not:
                    output = !ReadInput("in");
                    break;
                case BlockKind.TimerOnDelay:
                    if (runtimeStates is null)
                    {
                        errors.Add("SIM001: TimerOnDelay requires scan-cycle execution.");
                        continue;
                    }

                    var timerState = runtimeStates.GetOrCreate(
                        block.Id, static () => new OnDelayTimerRuntimeState());

                    var timerInput = ReadInput("in");
                    if (!timerInput)
                    {
                        timerState.AccumulatedTime = TimeSpan.Zero;
                        timerState.Output = false;
                    }
                    else
                    {
                        // The elapsed interval belongs to the state observed at
                        // the previous scan. Do not charge time from before IN rose.
                        if (timerState.PreviousInput)
                            timerState.AccumulatedTime += elapsedSincePreviousScan;

                        timerState.Output =
                            timerState.AccumulatedTime >= TimeSpan.FromMilliseconds(block.PresetMilliseconds);
                    }

                    timerState.PreviousInput = timerInput;
                    output = timerState.Output;
                    break;
                case BlockKind.Counter:
                    if (runtimeStates is null)
                    {
                        errors.Add("SIM001: Counter requires scan-cycle execution.");
                        continue;
                    }

                    var counterState = runtimeStates.GetOrCreate(
                        block.Id, static () => new CounterRuntimeState());
                    var countInput = ReadInput("cu");
                    if (ReadInput("r"))
                    {
                        counterState.Count = 0;
                        counterState.Output = false;
                    }
                    else
                    {
                        if (countInput && !counterState.PreviousInput && counterState.Count < long.MaxValue)
                            counterState.Count++;

                        counterState.Output = counterState.Count >= block.PresetCount;
                    }

                    counterState.PreviousInput = countInput;
                    counterValues[block.Id] = counterState.Count;
                    output = counterState.Output;
                    break;
                default:
                    errors.Add($"SIM002: Unsupported block kind '{block.Kind}'.");
                    continue;
            }

            values[(block.Id, "out")] = output;
        }

        return new SimulationResult(values, outputValues, errors, counterValues,
            numericValues, numericOutputValues, integerValues, integerOutputValues);
    }

    private static SimulationResult Failed(IEnumerable<string> errors) =>
        new(
            new Dictionary<(Guid, string), bool>(),
            new Dictionary<Guid, bool>(),
            errors);

    private static (IReadOnlyList<Guid>? Order, string? Error) BuildExecutionOrder(
        BlockProject project)
    {
        var indegree = project.Blocks.ToDictionary(block => block.Id, _ => 0);
        var outgoing = project.Blocks.ToDictionary(block => block.Id, _ => new List<Guid>());

        foreach (var connection in project.Connections)
        {
            indegree[connection.TargetBlockId]++;
            outgoing[connection.SourceBlockId].Add(connection.TargetBlockId);
        }

        var queue = new Queue<Guid>(indegree.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        var order = new List<Guid>(project.Blocks.Count);

        while (queue.TryDequeue(out var current))
        {
            order.Add(current);
            foreach (var target in outgoing[current])
            {
                indegree[target]--;
                if (indegree[target] == 0)
                    queue.Enqueue(target);
            }
        }

        if (order.Count != project.Blocks.Count)
            return (null, "SIM003: A combinational cycle was detected.");

        return (order, null);
    }
}
