namespace Logix.Core.Models;

/// <summary>
/// Electrical topology and editable wire geometry. Multiple segments may share
/// a junction vertex; visual routing never changes the logical connection graph.
/// </summary>
public sealed class WiringGraph
{
    public List<WireNode> Nodes { get; set; } = [];

    public List<WireSegment> Segments { get; set; } = [];
}
