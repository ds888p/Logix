namespace Logix.Core.Models;

public sealed class BlockProject
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string Name { get; set; } = "Untitled";

    public List<BlockNode> Blocks { get; set; } = [];

    /// <summary>Legacy logical edges retained while projects migrate to the wiring graph.</summary>
    public List<BlockConnection> Connections { get; set; } = [];

    /// <summary>Legacy route points retained for backwards compatibility.</summary>
    public List<WireJunction> Junctions { get; set; } = [];

    /// <summary>Shared electrical topology and independently editable wire segments.</summary>
    public WiringGraph Wiring { get; set; } = new();

    /// <summary>Project-wide typed variables, persisted with the project.</summary>
    public List<ProjectTag> Tags { get; set; } = [];
}
