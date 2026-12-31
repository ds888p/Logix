using Logix.Core.Models;

namespace Logix.Simulator;

/// <summary>
/// Runs deterministic PLC-style scans over a project. Time is supplied by the
/// caller so the runtime can be tested without wall-clock delays.
/// </summary>
public sealed class ScanCycleEngine
{
    private readonly SimulationEngine _simulationEngine;

    public long CycleCount { get; private set; }

    public TimeSpan ElapsedTime { get; private set; }

    public BlockRuntimeStateStore RuntimeStates { get; } = new();

    public ScanCycleEngine()
        : this(new SimulationEngine())
    {
    }

    public ScanCycleEngine(SimulationEngine simulationEngine)
    {
        _simulationEngine = simulationEngine ?? throw new ArgumentNullException(nameof(simulationEngine));
    }

    /// <summary>
    /// Executes one complete scan using an immutable snapshot of the input values.
    /// A failed scan does not advance the cycle counter or elapsed runtime.
    /// </summary>
    public ScanCycleResult ExecuteScan(
        BlockProject project,
        IReadOnlyDictionary<Guid, bool>? digitalInputs = null,
        TimeSpan elapsedSincePreviousScan = default)
    {
        ArgumentNullException.ThrowIfNull(project);

        if (elapsedSincePreviousScan < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSincePreviousScan),
                "Elapsed time between scans cannot be negative.");

        var inputSnapshot = digitalInputs is null
            ? new Dictionary<Guid, bool>()
            : new Dictionary<Guid, bool>(digitalInputs);

        var simulation = _simulationEngine.ExecuteScan(
            project, inputSnapshot, RuntimeStates, elapsedSincePreviousScan);
        if (!simulation.Succeeded)
            return new ScanCycleResult(CycleCount, ElapsedTime, simulation);

        RuntimeStates.RemoveBlocksNotIn(project);
        CycleCount++;
        ElapsedTime += elapsedSincePreviousScan;

        return new ScanCycleResult(CycleCount, ElapsedTime, simulation);
    }

    /// <summary>Resets scan metrics and all stateful block instances.</summary>
    public void Reset()
    {
        CycleCount = 0;
        ElapsedTime = TimeSpan.Zero;
        RuntimeStates.Clear();
    }
}
