using Logix.Core.Models;
using Logix.Core.Validation;

namespace Logix.Simulator;

/// <summary>
/// Executes the currently supported combinational Boolean blocks.
/// Stateful blocks (timers/counters) will be added with a scan-cycle context.
/// </summary>
public sealed class SimulationEngine
{
    private readonly ProjectValidator _validator = new();

    public SimulationResult Execute(
        BlockProject project,
        IReadOnlyDictionary<Guid, bool>? digitalInputs = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        digitalInputs ??= new Dictionary<Guid, bool>();

        var validationIssues = _validator.Validate(project);
        var errors = validationIssues
            .Where(issue => issue.Severity == ValidationSeverity.Error)
            .Select(issue => $"{issue.Code}: {issue.Message}")
            .ToList();

        if (errors.Count > 0)
            return new SimulationResult(
                new Dictionary<(Guid, string), bool>(),
                new Dictionary<Guid, bool>(),
                errors);

        var blocks = project.Blocks.ToDictionary(block => block.Id);
        var incoming = project.Connections
            .GroupBy(connection => connection.TargetBlockId)
            .ToDictionary(group => group.Key, group => group.ToArray());

        var orderResult = BuildExecutionOrder(project, incoming);
        if (orderResult.Error is not null)
        {
            errors.Add(orderResult.Error);
            return new SimulationResult(
                new Dictionary<(Guid, string), bool>(),
                new Dictionary<Guid, bool>(),
                errors);
        }

        var values = new Dictionary<(Guid BlockId, string PortId), bool>();
        var outputValues = new Dictionary<Guid, bool>();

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
                case BlockKind.Counter:
                    errors.Add($"SIM001: {block.Kind} is stateful and is not implemented yet.");
                    continue;
                default:
                    errors.Add($"SIM002: Unsupported block kind '{block.Kind}'.");
                    continue;
            }

            values[(block.Id, "out")] = output;
        }

        return new SimulationResult(values, outputValues, errors);
    }

    private static (IReadOnlyList<Guid>? Order, string? Error) BuildExecutionOrder(
        BlockProject project,
        IReadOnlyDictionary<Guid, BlockConnection[]> incoming)
    {
        var blocks = project.Blocks.ToDictionary(block => block.Id);
        var indegree = project.Blocks.ToDictionary(block => block.Id, _ => 0);
        var outgoing = project.Blocks.ToDictionary(block => block.Id, _ => new List<Guid>());

        foreach (var connection in project.Connections)
        {
            // Input blocks are sources; Output blocks are sinks. All other
            // blocks participate in the combinational dependency graph.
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
            return (null, "SIM003: A combinational cycle was detected. Add a stateful block to break the cycle.");

        return (order, null);
    }
}
