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
    [Fact]
    public void Ton_timer_activates_only_after_preset_time_has_elapsed()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 1000 };
        var output = new BlockNode { Kind = BlockKind.Output };
        var project = new BlockProject
        {
            Blocks = [input, timer, output],
            Connections =
            [
                new BlockConnection { SourceBlockId = input.Id, SourcePort = "out", TargetBlockId = timer.Id, TargetPort = "in" },
                new BlockConnection { SourceBlockId = timer.Id, SourcePort = "out", TargetBlockId = output.Id, TargetPort = "in" }
            ]
        };
        var engine = new ScanCycleEngine();
        var inputs = new Dictionary<Guid, bool> { [input.Id] = true };

        var first = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(400));
        var second = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(599));
        var third = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(1));

        Assert.True(first.Succeeded);
        Assert.False(first.Simulation.OutputValues[output.Id]);
        Assert.True(second.Succeeded);
        Assert.False(second.Simulation.OutputValues[output.Id]);
        Assert.True(third.Succeeded);
        Assert.True(third.Simulation.OutputValues[output.Id]);
        Assert.True(third.Simulation.Values[(timer.Id, "out")]);
        Assert.Equal(TimeSpan.FromSeconds(1),
            engine.RuntimeStates.GetOrCreate(timer.Id, () => new OnDelayTimerRuntimeState()).AccumulatedTime);
    }

    [Fact]
    public void Ton_timer_resets_when_input_becomes_false()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 500 };
        var project = new BlockProject
        {
            Blocks = [input, timer],
            Connections =
            [
                new BlockConnection { SourceBlockId = input.Id, SourcePort = "out", TargetBlockId = timer.Id, TargetPort = "in" }
            ]
        };
        var engine = new ScanCycleEngine();

        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(300));
        var reset = engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = false },
            TimeSpan.FromMilliseconds(10));

        Assert.True(reset.Succeeded);
        Assert.False(reset.Simulation.Values[(timer.Id, "out")]);
        Assert.True(engine.RuntimeStates.TryGet<OnDelayTimerRuntimeState>(timer.Id, out var state));
        Assert.Equal(TimeSpan.Zero, state!.AccumulatedTime);
        Assert.False(state.Output);
    }

    [Fact]
    public void Ton_timer_restarts_timing_after_input_returns()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 200 };
        var project = new BlockProject
        {
            Blocks = [input, timer],
            Connections =
            [
                new BlockConnection { SourceBlockId = input.Id, SourcePort = "out", TargetBlockId = timer.Id, TargetPort = "in" }
            ]
        };
        var engine = new ScanCycleEngine();

        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(150));
        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = false },
            TimeSpan.FromMilliseconds(10));
        var restarted = engine.ExecuteScan(project,
            new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(150));

        Assert.False(restarted.Simulation.Values[(timer.Id, "out")]);
        Assert.Equal(TimeSpan.FromMilliseconds(150),
            engine.RuntimeStates.GetOrCreate(timer.Id, () => new OnDelayTimerRuntimeState()).AccumulatedTime);
    }

    [Fact]
    public void Ton_timer_rejects_non_positive_preset()
    {
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 0 };
        var engine = new ScanCycleEngine();

        var result = engine.ExecuteScan(new BlockProject { Blocks = [timer] },
            elapsedSincePreviousScan: TimeSpan.FromSeconds(1));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Simulation.Errors, error => error.StartsWith("TMR001:"));
        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(0, engine.RuntimeStates.Count);
    }

    [Fact]
    public void Failed_scan_does_not_partially_advance_timer_state_when_counter_is_unsupported()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 1000 };
        var counter = new BlockNode { Kind = BlockKind.Counter };
        var project = new BlockProject { Blocks = [input, timer, counter] };
        var engine = new ScanCycleEngine();

        var result = engine.ExecuteScan(project,
            new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(250));

        Assert.False(result.Succeeded);
        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(0, engine.RuntimeStates.Count);
    }

}
