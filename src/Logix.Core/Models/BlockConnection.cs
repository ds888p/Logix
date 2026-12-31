namespace Logix.Core.Models;

/// <summary>
/// Connects one output port to one input port.
/// Port identifiers are strings so block definitions can evolve without
/// changing the project file schema for every new block type.
/// </summary>
public sealed class BlockConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid SourceBlockId { get; set; }

    public string SourcePort { get; set; } = "out";

    public Guid TargetBlockId { get; set; }

    public string TargetPort { get; set; } = "in";

    /// <summary>Ordered visual junction IDs between the source and target ports.</summary>
    public List<Guid> JunctionIds { get; set; } = [];
}
