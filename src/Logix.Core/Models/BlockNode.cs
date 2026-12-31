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

    public double X { get; set; }

    public double Y { get; set; }

    /// <summary>TON preset duration in milliseconds. Ignored by other block kinds.</summary>
    public int PresetMilliseconds { get; set; } = 1000;

    /// <summary>CTU preset count. Ignored by other block kinds.</summary>
    public int PresetCount { get; set; } = 1;

    /// <summary>Configured value for RealConstant blocks. Ignored by other kinds.</summary>
    public double NumericValue { get; set; }

    /// <summary>Configured signed 64-bit value for IntegerConstant blocks.</summary>
    public long IntegerValue { get; set; }
}
