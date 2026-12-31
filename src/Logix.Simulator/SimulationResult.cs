namespace Logix.Simulator;

public sealed class SimulationResult
{
    public IReadOnlyDictionary<(Guid BlockId, string PortId), bool> Values { get; }
    public IReadOnlyDictionary<Guid, bool> OutputValues { get; }
    public IReadOnlyDictionary<Guid, long> CounterValues { get; }
    public IReadOnlyDictionary<(Guid BlockId, string PortId), double> NumericValues { get; }
    public IReadOnlyDictionary<Guid, double> NumericOutputValues { get; }
    public IReadOnlyDictionary<(Guid BlockId, string PortId), long> IntegerValues { get; }
    public IReadOnlyDictionary<Guid, long> IntegerOutputValues { get; }
    public IReadOnlyList<string> Errors { get; }

    public bool Succeeded => Errors.Count == 0;

    public SimulationResult(
        IDictionary<(Guid BlockId, string PortId), bool> values,
        IDictionary<Guid, bool> outputValues,
        IEnumerable<string> errors,
        IDictionary<Guid, long>? counterValues = null,
        IDictionary<(Guid BlockId, string PortId), double>? numericValues = null,
        IDictionary<Guid, double>? numericOutputValues = null,
        IDictionary<(Guid BlockId, string PortId), long>? integerValues = null,
        IDictionary<Guid, long>? integerOutputValues = null)
    {
        Values = new Dictionary<(Guid BlockId, string PortId), bool>(values);
        OutputValues = new Dictionary<Guid, bool>(outputValues);
        CounterValues = counterValues is null
            ? new Dictionary<Guid, long>()
            : new Dictionary<Guid, long>(counterValues);
        NumericValues = numericValues is null
            ? new Dictionary<(Guid, string), double>()
            : new Dictionary<(Guid, string), double>(numericValues);
        NumericOutputValues = numericOutputValues is null
            ? new Dictionary<Guid, double>()
            : new Dictionary<Guid, double>(numericOutputValues);
        IntegerValues = integerValues is null
            ? new Dictionary<(Guid, string), long>()
            : new Dictionary<(Guid, string), long>(integerValues);
        IntegerOutputValues = integerOutputValues is null
            ? new Dictionary<Guid, long>()
            : new Dictionary<Guid, long>(integerOutputValues);
        Errors = errors.ToArray();
    }
}
