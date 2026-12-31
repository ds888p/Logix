namespace Logix.Core.Models;

public sealed class BlockProject
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string Name { get; set; } = "Untitled";

    public List<BlockNode> Blocks { get; set; } = [];

    public List<BlockConnection> Connections { get; set; } = [];

    /// <summary>Visual wire junctions; simulation uses logical connection endpoints only.</summary>
    public List<WireJunction> Junctions { get; set; } = [];

    /// <summary>Project-wide typed variables, persisted with the project.</summary>
    public List<ProjectTag> Tags { get; set; } = [];
}
