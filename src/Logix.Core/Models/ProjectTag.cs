namespace Logix.Core.Models;

/// <summary>
/// A named, typed project variable. Its initial value is configuration;
/// the live value will be owned by the runtime.
/// </summary>
public sealed class ProjectTag
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public BlockDataType DataType { get; set; } = BlockDataType.Boolean;

    public string Description { get; set; } = string.Empty;

    public bool InitialBooleanValue { get; set; }

    public long InitialIntegerValue { get; set; }

    public double InitialRealValue { get; set; }
}
