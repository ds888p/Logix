namespace Logix.Core.Models;

/// <summary>
/// A block's persistent position and identity in a Logix project.
/// Runtime state is deliberately kept outside this model.
/// </summary>
public sealed class BlockNode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public BlockKind Kind { get; set; }

    public string Name { get; set; } = string.Empty;

    public double X { get; set; }

    public double Y { get; set; }
}
