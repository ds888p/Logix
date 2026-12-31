namespace Logix.Core.Models;

/// <summary>
/// A block's persistent position, identity and configuration in a Logix project.
/// Runtime state is deliberately kept outside this model.
/// </summary>
public sealed class BlockNode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public BlockKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Optional PLC symbol name for physical input/output blocks.</summary>
    public string TagName { get; set; } = string.Empty;
    /// <summary>Name of the project tag accessed by a typed Tag Read/Write block.</summary>
    public string ReferencedTagName { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public int PresetMilliseconds { get; set; } = 1000;
    public int PresetCount { get; set; } = 1;
    public double NumericValue { get; set; }
    public long IntegerValue { get; set; }
}
