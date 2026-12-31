namespace Logix.Core.Models;

/// <summary>Identifies whether a wiring graph vertex is a block terminal or a junction.</summary>
public enum WireNodeKind
{
    Terminal,
    Junction,
    Bend
}
