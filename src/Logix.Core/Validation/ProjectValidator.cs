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

        var tagNames = new Dictionary<string, BlockNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in project.Blocks.Where(IsPhysicalIoBlock))
        {
            if (string.IsNullOrWhiteSpace(block.TagName))
                continue;

            var tagName = block.TagName.Trim();
            if (!IsValidTagName(tagName))
            {
                issues.Add(new(ValidationSeverity.Error, "TAG001",
                    $"Tag name '{block.TagName}' is invalid. Use a letter or underscore first, followed by letters, digits or underscores.",
                    block.Id));
                continue;
            }

            if (tagNames.TryGetValue(tagName, out var existing))
                issues.Add(new(ValidationSeverity.Error, "TAG002",
                    $"Tag name '{tagName}' is already used by block '{existing.Name}'.",
                    block.Id));
            else
                tagNames.Add(tagName, block);
        }

        var projectTagNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var projectTagIds = new HashSet<Guid>();
        foreach (var tag in project.Tags)
        {
            if (!projectTagIds.Add(tag.Id))
                issues.Add(new(ValidationSeverity.Error, "TAG003",
                    $"Duplicate project tag ID '{tag.Id}'."));

            if (string.IsNullOrWhiteSpace(tag.Name) || !IsValidTagName(tag.Name.Trim()))
            {
                issues.Add(new(ValidationSeverity.Error, "TAG004",
                    $"Project tag name '{tag.Name}' is invalid. Use a letter or underscore first, followed by letters, digits or underscores."));
            }
            else if (!projectTagNames.Add(tag.Name.Trim()))
            {
                issues.Add(new(ValidationSeverity.Error, "TAG005",
                    $"Project tag name '{tag.Name}' is already defined."));
            }

            if (!Enum.IsDefined(tag.DataType))
                issues.Add(new(ValidationSeverity.Error, "TAG006",
                    $"Project tag '{tag.Name}' has an unsupported data type '{tag.DataType}'."));

            if (tag.DataType == BlockDataType.Real && !double.IsFinite(tag.InitialRealValue))
                issues.Add(new(ValidationSeverity.Error, "TAG007",
                    $"Initial value for Real tag '{tag.Name}' must be finite."));
        }

        var projectTagsByName = project.Tags
            .Where(tag => !string.IsNullOrWhiteSpace(tag.Name))
            .GroupBy(tag => tag.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var writeTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in project.Blocks.Where(IsProjectTagBlock))
        {
            if (string.IsNullOrWhiteSpace(block.ReferencedTagName) ||
                !projectTagsByName.TryGetValue(block.ReferencedTagName.Trim(), out var referencedTag))
            {
                issues.Add(new(ValidationSeverity.Error, "TAG008",
                    $"Referenced project tag '{block.ReferencedTagName}' does not exist.", block.Id));
                continue;
            }

            var expectedType = GetProjectTagBlockType(block.Kind);
            if (referencedTag.DataType != expectedType)
                issues.Add(new(ValidationSeverity.Error, "TAG009",
                    $"Block {block.Kind} requires a {expectedType} tag, but '{referencedTag.Name}' is {referencedTag.DataType}.", block.Id));

            if (IsProjectTagWriteBlock(block.Kind) && !writeTargets.Add(referencedTag.Name))
                issues.Add(new(ValidationSeverity.Error, "TAG010",
                    $"Project tag '{referencedTag.Name}' has more than one write block.", block.Id));
        }

        var junctionIds = new HashSet<Guid>();
        foreach (var junction in project.Junctions ?? [])
        {
            if (!junctionIds.Add(junction.Id))
                issues.Add(new(ValidationSeverity.Error, "WIR001",
                    $"Duplicate wire junction ID '{junction.Id}'."));
            if (!double.IsFinite(junction.X) || !double.IsFinite(junction.Y))
                issues.Add(new(ValidationSeverity.Error, "WIR002",
                    $"Wire junction '{junction.Id}' has invalid coordinates."));
        }

        var wiring = project.Wiring;
        if (wiring is not null && (wiring.Nodes.Count > 0 || wiring.Segments.Count > 0))
        {
            var wireNodeIds = new HashSet<Guid>();
            foreach (var node in wiring.Nodes)
            {
                if (!wireNodeIds.Add(node.Id))
                    issues.Add(new(ValidationSeverity.Error, "WIR005",
                        $"Duplicate wiring node ID '{node.Id}'."));

                if (node.Kind is WireNodeKind.Junction or WireNodeKind.Bend &&
                    (!double.IsFinite(node.X) || !double.IsFinite(node.Y)))
                    issues.Add(new(ValidationSeverity.Error, "WIR006",
                        $"Wiring junction '{node.Id}' has invalid coordinates."));

                if (node.Kind == WireNodeKind.Terminal &&
                    (node.BlockId is null || string.IsNullOrWhiteSpace(node.PortId)))
                    issues.Add(new(ValidationSeverity.Error, "WIR007",
                        $"Wiring terminal '{node.Id}' has no block or port reference."));
            }

            var edgeKeys = new HashSet<(Guid First, Guid Second)>();
            foreach (var segment in wiring.Segments)
            {
                if (!wireNodeIds.Contains(segment.StartNodeId) ||
                    !wireNodeIds.Contains(segment.EndNodeId))
                    issues.Add(new(ValidationSeverity.Error, "WIR008",
                        $"Wire segment '{segment.Id}' references a missing node."));

                if (segment.StartNodeId == segment.EndNodeId)
                    issues.Add(new(ValidationSeverity.Error, "WIR009",
                        $"Wire segment '{segment.Id}' connects a node to itself."));

                var key = segment.StartNodeId.CompareTo(segment.EndNodeId) <= 0
                    ? (segment.StartNodeId, segment.EndNodeId)
                    : (segment.EndNodeId, segment.StartNodeId);
                if (!edgeKeys.Add(key))
                    issues.Add(new(ValidationSeverity.Error, "WIR010",
                        $"Duplicate wire segment between '{key.Item1}' and '{key.Item2}'."));
            }
        }

        var connectedInputs = new HashSet<(Guid BlockId, string PortId)>();
        var duplicateConnections = new HashSet<(Guid Source, string SourcePort, Guid Target, string TargetPort)>();

        foreach (var connection in project.Connections)
        {
            var pathJunctions = new HashSet<Guid>();
            foreach (var junctionId in connection.JunctionIds ?? [])
            {
                if (!junctionIds.Contains(junctionId))
                    issues.Add(new(ValidationSeverity.Error, "WIR003",
                        $"Connection references missing wire junction '{junctionId}'.",
                        ConnectionId: connection.Id));
                if (!pathJunctions.Add(junctionId))
                    issues.Add(new(ValidationSeverity.Error, "WIR004",
                        $"Connection repeats wire junction '{junctionId}'.",
                        ConnectionId: connection.Id));
            }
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

    private static bool IsProjectTagBlock(BlockNode block) => block.Kind is
        BlockKind.BooleanTagRead or BlockKind.BooleanTagWrite or
        BlockKind.IntegerTagRead or BlockKind.IntegerTagWrite or
        BlockKind.RealTagRead or BlockKind.RealTagWrite;

    private static bool IsProjectTagWriteBlock(BlockKind kind) => kind is
        BlockKind.BooleanTagWrite or BlockKind.IntegerTagWrite or BlockKind.RealTagWrite;

    private static BlockDataType GetProjectTagBlockType(BlockKind kind) => kind switch
    {
        BlockKind.BooleanTagRead or BlockKind.BooleanTagWrite => BlockDataType.Boolean,
        BlockKind.IntegerTagRead or BlockKind.IntegerTagWrite => BlockDataType.Integer,
        BlockKind.RealTagRead or BlockKind.RealTagWrite => BlockDataType.Real,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static bool IsPhysicalIoBlock(BlockNode block) => block.Kind is
        BlockKind.Input or BlockKind.Output or BlockKind.RealInput or
        BlockKind.RealOutput or BlockKind.IntegerInput or BlockKind.IntegerOutput;

    private static bool IsValidTagName(string name)
    {
        if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
            return false;

        return name.Skip(1).All(character =>
            char.IsLetterOrDigit(character) || character == '_');
    }
}
