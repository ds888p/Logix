namespace Logix.Core.Models;

/// <summary>
/// A vertex in the electrical wiring graph. Terminal coordinates are resolved
/// from the owning block and port; junction coordinates are stored in the project.
/// </summary>
public sealed class WireNode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public WireNodeKind Kind { get; set; }

    public Guid? BlockId { get; set; }

    public string PortId { get; set; } = string.Empty;

    public bool IsOutput { get; set; }

    public double X { get; set; }

    public double Y { get; set; }
}
