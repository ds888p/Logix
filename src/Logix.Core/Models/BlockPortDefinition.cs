namespace Logix.Core.Models;

/// <summary>
/// Describes a named, typed input or output on a block kind.
/// Port definitions are shared by the editor, validator and simulator.
/// </summary>
public sealed record BlockPortDefinition(
    string Id,
    string DisplayName,
    BlockPortDirection Direction,
    BlockDataType DataType);
