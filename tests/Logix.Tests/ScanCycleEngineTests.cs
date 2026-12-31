using Logix.Core.Models;
using Logix.Simulator;
using Xunit;

namespace Logix.Tests;

public sealed class ScanCycleEngineTests
{
    [Fact]
    public void Successful_scans_advance_cycle_and_elapsed_time()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var output = new BlockNode { Kind = BlockKind.Output };
        var project = new BlockProject
        {
            Blocks = [input, output],
            Connections =
            [
                new BlockConnection
                {
                    SourceBlockId = input.Id,
                    SourcePort = "out",
                    TargetBlockId = output.Id,
                    TargetPort = "in"
                }
            ]
        };
        var engine = new ScanCycleEngine();

        var first = engine.ExecuteScan(
            project,
            new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(10));
        var second = engine.ExecuteScan(
            project,
            new Dictionary<Guid, bool> { [input.Id] = false },
            TimeSpan.FromMilliseconds(15));

        Assert.True(first.Succeeded);
        Assert.Equal(1, first.CycleNumber);
        Assert.Equal(TimeSpan.FromMilliseconds(10), first.ElapsedTime);
        Assert.True(first.Simulation.OutputValues[output.Id]);

        Assert.True(second.Succeeded);
        Assert.Equal(2, second.CycleNumber);
        Assert.Equal(TimeSpan.FromMilliseconds(25), second.ElapsedTime);
        Assert.False(second.Simulation.OutputValues[output.Id]);

        Assert.Equal(2, engine.CycleCount);
        Assert.Equal(TimeSpan.FromMilliseconds(25), engine.ElapsedTime);
    }

    [Fact]
    public void Failed_scan_does_not_advance_runtime_metrics()
    {
        var invalidProject = new BlockProject
        {
            Blocks = [new BlockNode { Kind = BlockKind.TimerOnDelay }]
        };
        var engine = new ScanCycleEngine();

        var result = engine.ExecuteScan(
            invalidProject,
            elapsedSincePreviousScan: TimeSpan.FromSeconds(1));

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.CycleNumber);
        Assert.Equal(TimeSpan.Zero, result.ElapsedTime);
        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(TimeSpan.Zero, engine.ElapsedTime);
    }

    [Fact]
    public void Negative_elapsed_time_is_rejected()
    {
        var engine = new ScanCycleEngine();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            engine.ExecuteScan(new BlockProject(), elapsedSincePreviousScan: TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public void Reset_clears_cycle_count_and_elapsed_time()
    {
        var engine = new ScanCycleEngine();
        var project = new BlockProject();

        engine.ExecuteScan(project, elapsedSincePreviousScan: TimeSpan.FromSeconds(2));
        engine.Reset();

        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(TimeSpan.Zero, engine.ElapsedTime);

        var next = engine.ExecuteScan(project);
        Assert.Equal(1, next.CycleNumber);
        Assert.Equal(TimeSpan.Zero, next.ElapsedTime);
    }
}
