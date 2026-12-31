namespace Logix.Core.Models;

/// <summary>A persisted visual routing point shared by one or more wire paths.</summary>
public sealed class WireJunction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public double X { get; set; }
    public double Y { get; set; }
}
