using Logix.Core.Models;

namespace Logix.Core.Definitions;

/// <summary>
/// The single source of truth for block ports and data types.
/// Keep this assembly independent of WPF and hardware-specific code.
/// </summary>
public static class BlockDefinitionCatalog
{
    private static readonly IReadOnlyDictionary<BlockKind, BlockDefinition> Definitions =
        new Dictionary<BlockKind, BlockDefinition>
        {
            [BlockKind.Input] = new(BlockKind.Input, "Digital Input",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Output] = new(BlockKind.Output, "Digital Output",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean)
            ]),
            [BlockKind.And] = new(BlockKind.And, "AND",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Or] = new(BlockKind.Or, "OR",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Not] = new(BlockKind.Not, "NOT",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.TimerOnDelay] = new(BlockKind.TimerOnDelay, "On-delay Timer",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "Q", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Counter] = new(BlockKind.Counter, "Counter",
            [
                Port("cu", "CU", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("r", "R", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "Q", BlockPortDirection.Output, BlockDataType.Boolean)
            ])
        };

    public static IReadOnlyCollection<BlockDefinition> All => Definitions.Values.ToArray();

    public static bool TryGet(BlockKind kind, out BlockDefinition definition) =>
        Definitions.TryGetValue(kind, out definition!);

    public static BlockDefinition Get(BlockKind kind) =>
        Definitions.TryGetValue(kind, out var definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown block kind.");

    private static BlockPortDefinition Port(
        string id,
        string displayName,
        BlockPortDirection direction,
        BlockDataType dataType) =>
        new(id, displayName, direction, dataType);
}
