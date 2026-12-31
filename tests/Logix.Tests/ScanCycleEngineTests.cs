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
    public void Typed_inputs_are_snapshotted_and_applied_on_each_scan()
    {
        var realInput = new BlockNode { Kind = BlockKind.RealInput };
        var integerInput = new BlockNode { Kind = BlockKind.IntegerInput };
        var realOutput = new BlockNode { Kind = BlockKind.RealOutput };
        var integerOutput = new BlockNode { Kind = BlockKind.IntegerOutput };
        var project = new BlockProject
        {
            Blocks = [realInput, integerInput, realOutput, integerOutput],
            Connections =
            [
                new BlockConnection { SourceBlockId = realInput.Id, SourcePort = "out", TargetBlockId = realOutput.Id, TargetPort = "in" },
                new BlockConnection { SourceBlockId = integerInput.Id, SourcePort = "out", TargetBlockId = integerOutput.Id, TargetPort = "in" }
            ]
        };
        var engine = new ScanCycleEngine();

        var first = engine.ExecuteScan(project,
            realInputs: new Dictionary<Guid, double> { [realInput.Id] = 1.25 },
            integerInputs: new Dictionary<Guid, long> { [integerInput.Id] = 7 });
        var second = engine.ExecuteScan(project,
            realInputs: new Dictionary<Guid, double> { [realInput.Id] = 9.5 },
            integerInputs: new Dictionary<Guid, long> { [integerInput.Id] = 42 });

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(1.25, first.Simulation.NumericOutputValues[realOutput.Id]);
        Assert.Equal(7, first.Simulation.IntegerOutputValues[integerOutput.Id]);
        Assert.Equal(9.5, second.Simulation.NumericOutputValues[realOutput.Id]);
        Assert.Equal(42, second.Simulation.IntegerOutputValues[integerOutput.Id]);
    }

    [Fact]
    public void Failed_scan_does_not_advance_runtime_metrics()
    {
        var duplicateId = Guid.NewGuid();
        var invalidProject = new BlockProject
        {
            Blocks = [
                new BlockNode { Id = duplicateId, Kind = BlockKind.Input },
                new BlockNode { Id = duplicateId, Kind = BlockKind.Output }
            ]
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

        var first = engine.ExecuteScan(project, inputs, TimeSpan.Zero);
        var second = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(400));
        var third = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(599));
        var fourth = engine.ExecuteScan(project, inputs, TimeSpan.FromMilliseconds(1));

        Assert.True(first.Succeeded);
        Assert.False(first.Simulation.OutputValues[output.Id]);
        Assert.True(second.Succeeded);
        Assert.False(second.Simulation.OutputValues[output.Id]);
        Assert.True(third.Succeeded);
        Assert.False(third.Simulation.OutputValues[output.Id]);
        Assert.True(fourth.Succeeded);
        Assert.True(fourth.Simulation.OutputValues[output.Id]);
        Assert.True(fourth.Simulation.Values[(timer.Id, "out")]);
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

        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = true });
        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = false },
            TimeSpan.FromMilliseconds(10));
        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = true });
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
    public void Failed_scan_does_not_partially_advance_timer_state_when_project_is_invalid()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var timer = new BlockNode { Kind = BlockKind.TimerOnDelay, PresetMilliseconds = 1000 };
        var duplicate = new BlockNode { Id = input.Id, Kind = BlockKind.Counter };
        var project = new BlockProject { Blocks = [input, timer, duplicate] };
        var engine = new ScanCycleEngine();

        var result = engine.ExecuteScan(project,
            new Dictionary<Guid, bool> { [input.Id] = true },
            TimeSpan.FromMilliseconds(250));

        Assert.False(result.Succeeded);
        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(0, engine.RuntimeStates.Count);
    }


    [Fact]
    public void Counter_increments_once_per_rising_edge_and_activates_at_preset()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var counter = new BlockNode { Kind = BlockKind.Counter, PresetCount = 2 };
        var output = new BlockNode { Kind = BlockKind.Output };
        var project = new BlockProject
        {
            Blocks = [input, counter, output],
            Connections =
            [
                new BlockConnection { SourceBlockId = input.Id, SourcePort = "out", TargetBlockId = counter.Id, TargetPort = "cu" },
                new BlockConnection { SourceBlockId = counter.Id, SourcePort = "out", TargetBlockId = output.Id, TargetPort = "in" }
            ]
        };
        var engine = new ScanCycleEngine();
        var inputs = new Dictionary<Guid, bool> { [input.Id] = true };

        var firstHigh = engine.ExecuteScan(project, inputs);
        var heldHigh = engine.ExecuteScan(project, inputs);
        var low = engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = false });
        var secondHigh = engine.ExecuteScan(project, inputs);

        Assert.True(firstHigh.Succeeded);
        Assert.Equal(1, firstHigh.Simulation.CounterValues[counter.Id]);
        Assert.False(firstHigh.Simulation.OutputValues[output.Id]);
        Assert.Equal(1, heldHigh.Simulation.CounterValues[counter.Id]);
        Assert.Equal(1, low.Simulation.CounterValues[counter.Id]);
        Assert.Equal(2, secondHigh.Simulation.CounterValues[counter.Id]);
        Assert.True(secondHigh.Simulation.OutputValues[output.Id]);
        Assert.True(secondHigh.Simulation.Values[(counter.Id, "out")]);
    }

    [Fact]
    public void Counter_reset_clears_count_and_output()
    {
        var countInput = new BlockNode { Kind = BlockKind.Input };
        var resetInput = new BlockNode { Kind = BlockKind.Input };
        var counter = new BlockNode { Kind = BlockKind.Counter, PresetCount = 1 };
        var project = new BlockProject
        {
            Blocks = [countInput, resetInput, counter],
            Connections =
            [
                new BlockConnection { SourceBlockId = countInput.Id, SourcePort = "out", TargetBlockId = counter.Id, TargetPort = "cu" },
                new BlockConnection { SourceBlockId = resetInput.Id, SourcePort = "out", TargetBlockId = counter.Id, TargetPort = "r" }
            ]
        };
        var engine = new ScanCycleEngine();

        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [countInput.Id] = true });
        var reset = engine.ExecuteScan(project, new Dictionary<Guid, bool>
        {
            [countInput.Id] = true,
            [resetInput.Id] = true
        });

        Assert.True(reset.Succeeded);
        Assert.Equal(0, reset.Simulation.CounterValues[counter.Id]);
        Assert.False(reset.Simulation.Values[(counter.Id, "out")]);
    }

    [Fact]
    public void Counter_rejects_non_positive_preset()
    {
        var counter = new BlockNode { Kind = BlockKind.Counter, PresetCount = 0 };
        var engine = new ScanCycleEngine();

        var result = engine.ExecuteScan(new BlockProject { Blocks = [counter] });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Simulation.Errors, error => error.StartsWith("CTU001:"));
        Assert.Equal(0, engine.CycleCount);
        Assert.Equal(0, engine.RuntimeStates.Count);
    }

    [Fact]
    public void Counter_state_is_cleared_when_block_is_removed()
    {
        var input = new BlockNode { Kind = BlockKind.Input };
        var counter = new BlockNode { Kind = BlockKind.Counter };
        var project = new BlockProject
        {
            Blocks = [input, counter],
            Connections =
            [
                new BlockConnection { SourceBlockId = input.Id, SourcePort = "out", TargetBlockId = counter.Id, TargetPort = "cu" }
            ]
        };
        var engine = new ScanCycleEngine();
        engine.ExecuteScan(project, new Dictionary<Guid, bool> { [input.Id] = true });
        Assert.True(engine.RuntimeStates.TryGet<CounterRuntimeState>(counter.Id, out _));

        project.Blocks.Remove(counter);
        project.Connections.Clear();
        var afterRemoval = engine.ExecuteScan(project);

        Assert.True(afterRemoval.Succeeded);
        Assert.False(engine.RuntimeStates.TryGet<CounterRuntimeState>(counter.Id, out _));
    }

}
