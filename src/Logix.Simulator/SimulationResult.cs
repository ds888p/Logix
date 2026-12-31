namespace Logix.Simulator;

public sealed class SimulationResult
{
    public IReadOnlyDictionary<(Guid BlockId, string PortId), bool> Values { get; }
    public IReadOnlyDictionary<Guid, bool> OutputValues { get; }
    public IReadOnlyList<string> Errors { get; }

    public bool Succeeded => Errors.Count == 0;

    public SimulationResult(
        IDictionary<(Guid BlockId, string PortId), bool> values,
        IDictionary<Guid, bool> outputValues,
        IEnumerable<string> errors)
    {
        Values = new Dictionary<(Guid BlockId, string PortId), bool>(values);
        OutputValues = new Dictionary<Guid, bool>(outputValues);
        Errors = errors.ToArray();
    }
}
