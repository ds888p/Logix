using Logix.Core.Definitions;
using Logix.Core.Models;

namespace Logix.Core.Validation;

/// <summary>
/// Validates project graph structure and block configuration before execution.
/// </summary>
public sealed class ProjectValidator
{
    public IReadOnlyList<ProjectValidationIssue> Validate(BlockProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var issues = new List<ProjectValidationIssue>();
        var blocksById = new Dictionary<Guid, BlockNode>();

        foreach (var block in project.Blocks)
        {
            if (!blocksById.TryAdd(block.Id, block))
                issues.Add(new(ValidationSeverity.Error, "BLK001",
                    $"Duplicate block ID '{block.Id}'.", block.Id));

            if (!BlockDefinitionCatalog.TryGet(block.Kind, out _))
                issues.Add(new(ValidationSeverity.Error, "BLK002",
                    $"Block kind '{block.Kind}' is not supported.", block.Id));

            if (block.Kind == BlockKind.TimerOnDelay && block.PresetMilliseconds <= 0)
                issues.Add(new(ValidationSeverity.Error, "TMR001",
                    "TON preset must be greater than zero milliseconds.", block.Id));

            if (block.Kind == BlockKind.Counter && block.PresetCount <= 0)
                issues.Add(new(ValidationSeverity.Error, "CTU001",
                    "CTU preset count must be greater than zero.", block.Id));

            if (block.Kind == BlockKind.RealConstant && !double.IsFinite(block.NumericValue))
                issues.Add(new(ValidationSeverity.Error, "NUM001",
                    "Real constant must be a finite number.", block.Id));
        }

        var connectedInputs = new HashSet<(Guid BlockId, string PortId)>();
        var duplicateConnections = new HashSet<(Guid Source, string SourcePort, Guid Target, string TargetPort)>();

        foreach (var connection in project.Connections)
        {
            if (!blocksById.TryGetValue(connection.SourceBlockId, out var source))
            {
                issues.Add(new(ValidationSeverity.Error, "CON001",
                    "Connection references a source block that does not exist.",
                    ConnectionId: connection.Id));
                continue;
            }

            if (!blocksById.TryGetValue(connection.TargetBlockId, out var target))
            {
                issues.Add(new(ValidationSeverity.Error, "CON002",
                    "Connection references a target block that does not exist.",
                    ConnectionId: connection.Id));
                continue;
            }

            if (source.Id == target.Id)
            {
                issues.Add(new(ValidationSeverity.Error, "CON003",
                    "A block cannot connect to itself.", target.Id, connection.Id));
                continue;
            }

            if (!BlockDefinitionCatalog.TryGet(source.Kind, out var sourceDefinition) ||
                !BlockDefinitionCatalog.TryGet(target.Kind, out var targetDefinition))
                continue;

            var sourcePort = sourceDefinition.FindPort(
                connection.SourcePort, BlockPortDirection.Output);
            var targetPort = targetDefinition.FindPort(
                connection.TargetPort, BlockPortDirection.Input);

            if (sourcePort is null)
            {
                issues.Add(new(ValidationSeverity.Error, "CON004",
                    $"'{connection.SourcePort}' is not an output port on {source.Kind}.",
                    source.Id, connection.Id));
                continue;
            }

            if (targetPort is null)
            {
                issues.Add(new(ValidationSeverity.Error, "CON005",
                    $"'{connection.TargetPort}' is not an input port on {target.Kind}.",
                    target.Id, connection.Id));
                continue;
            }

            if (sourcePort.DataType != targetPort.DataType)
            {
                issues.Add(new(ValidationSeverity.Error, "CON006",
                    $"Cannot connect {sourcePort.DataType} to {targetPort.DataType}.",
                    target.Id, connection.Id));
                continue;
            }

            if (!connectedInputs.Add((target.Id, targetPort.Id)))
                issues.Add(new(ValidationSeverity.Error, "CON007",
                    $"Input '{targetPort.DisplayName}' has more than one connection.",
                    target.Id, connection.Id));

            if (!duplicateConnections.Add((
                    source.Id, sourcePort.Id, target.Id, targetPort.Id)))
                issues.Add(new(ValidationSeverity.Error, "CON008",
                    "Duplicate connection.", target.Id, connection.Id));
        }

        return issues;
    }
}
