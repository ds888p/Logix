namespace Logix.Simulator;

/// <summary>The outcome and runtime position after a scan attempt.</summary>
public sealed class ScanCycleResult
{
    public long CycleNumber { get; }

    public TimeSpan ElapsedTime { get; }

    public SimulationResult Simulation { get; }

    public bool Succeeded => Simulation.Succeeded;

    public ScanCycleResult(long cycleNumber, TimeSpan elapsedTime, SimulationResult simulation)
    {
        CycleNumber = cycleNumber;
        ElapsedTime = elapsedTime;
        Simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    }
}
