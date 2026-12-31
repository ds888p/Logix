using Logix.Core.Models;

namespace Logix.Core.Definitions;

public sealed class BlockDefinition
{
    public BlockKind Kind { get; }
    public string DisplayName { get; }
    public IReadOnlyList<BlockPortDefinition> Ports { get; }

    public IReadOnlyList<BlockPortDefinition> Inputs =>
        Ports.Where(port => port.Direction == BlockPortDirection.Input).ToArray();

    public IReadOnlyList<BlockPortDefinition> Outputs =>
        Ports.Where(port => port.Direction == BlockPortDirection.Output).ToArray();

    public BlockDefinition(BlockKind kind, string displayName, IEnumerable<BlockPortDefinition> ports)
    {
        Kind = kind;
        DisplayName = displayName;
        Ports = ports.ToArray();
    }

    public BlockPortDefinition? FindPort(string portId, BlockPortDirection direction) =>
        Ports.FirstOrDefault(port =>
            port.Direction == direction &&
            string.Equals(port.Id, portId, StringComparison.Ordinal));
}
