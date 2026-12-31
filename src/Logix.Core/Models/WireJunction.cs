namespace Logix.Core.Models;

/// <summary>
/// A persisted route point. Connection points may start branches; bend points
/// only shape the wire path and remain electrically transparent.
/// </summary>
public sealed class WireJunction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public double X { get; set; }
    public double Y { get; set; }
    public bool IsConnectionPoint { get; set; } = true;
}
