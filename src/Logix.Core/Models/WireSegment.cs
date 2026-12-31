namespace Logix.Core.Models;

/// <summary>A separately editable physical segment between two wiring graph vertices.</summary>
public sealed class WireSegment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StartNodeId { get; set; }

    public Guid EndNodeId { get; set; }
}
