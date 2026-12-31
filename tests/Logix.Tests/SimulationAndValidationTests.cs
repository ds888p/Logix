using Logix.Core.Definitions;
using Logix.Core.Models;
using Logix.Core.Validation;
using Logix.Simulator;
using Xunit;

namespace Logix.Tests;

public sealed class SimulationEngineTests
{
    private readonly SimulationEngine _engine = new();

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Input_connected_to_output_propagates_value(bool inputValue, bool expected)
    {
        var input = NewBlock(BlockKind.Input);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [input, output],
            [Connect(input, "out", output, "in")]);

        var result = _engine.Execute(project, new Dictionary<Guid, bool>
        {
            [input.Id] = inputValue
        });

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.OutputValues[output.Id]);
        Assert.Equal(expected, result.Values[(input.Id, "out")]);
        Assert.Equal(expected, result.Values[(output.Id, "in")]);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void And_block_returns_expected_truth_table(bool a, bool b, bool expected)
    {
        var inputA = NewBlock(BlockKind.Input);
        var inputB = NewBlock(BlockKind.Input);
        var and = NewBlock(BlockKind.And);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [inputA, inputB, and, output],
            [
                Connect(inputA, "out", and, "in1"),
                Connect(inputB, "out", and, "in2"),
                Connect(and, "out", output, "in")
            ]);

        var result = _engine.Execute(project, Inputs(inputA, a, inputB, b));

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.OutputValues[output.Id]);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void Or_block_returns_expected_truth_table(bool a, bool b, bool expected)
    {
        var inputA = NewBlock(BlockKind.Input);
        var inputB = NewBlock(BlockKind.Input);
        var or = NewBlock(BlockKind.Or);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [inputA, inputB, or, output],
            [
                Connect(inputA, "out", or, "in1"),
                Connect(inputB, "out", or, "in2"),
                Connect(or, "out", output, "in")
            ]);

        var result = _engine.Execute(project, Inputs(inputA, a, inputB, b));

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.OutputValues[output.Id]);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Not_block_inverts_input(bool inputValue, bool expected)
    {
        var input = NewBlock(BlockKind.Input);
        var not = NewBlock(BlockKind.Not);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [input, not, output],
            [
                Connect(input, "out", not, "in"),
                Connect(not, "out", output, "in")
            ]);

        var result = _engine.Execute(project, new Dictionary<Guid, bool> { [input.Id] = inputValue });

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.OutputValues[output.Id]);
    }

    [Fact]
    public void Missing_digital_input_defaults_to_false()
    {
        var input = NewBlock(BlockKind.Input);
        var output = NewBlock(BlockKind.Output);
        var result = _engine.Execute(Project(
            [input, output],
            [Connect(input, "out", output, "in")]));

        Assert.True(result.Succeeded);
        Assert.False(result.OutputValues[output.Id]);
    }

    [Fact]
    public void Combinational_cycle_is_reported()
    {
        var first = NewBlock(BlockKind.Not);
        var second = NewBlock(BlockKind.Not);
        var project = Project(
            [first, second],
            [
                Connect(first, "out", second, "in"),
                Connect(second, "out", first, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("SIM003:"));
    }

    [Fact]
    public void Stateful_timer_is_reported_as_not_implemented()
    {
        var timer = NewBlock(BlockKind.TimerOnDelay);
        var result = _engine.Execute(Project([timer], []));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("SIM001:"));
    }

    [Fact]
    public void Invalid_port_connection_is_rejected_before_execution()
    {
        var input = NewBlock(BlockKind.Input);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [input, output],
            [Connect(input, "wrong-port", output, "in")]);

        var result = _engine.Execute(project);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("CON004:"));
    }

    private static Dictionary<Guid, bool> Inputs(BlockNode first, bool firstValue, BlockNode second, bool secondValue)
        => new() { [first.Id] = firstValue, [second.Id] = secondValue };

    private static BlockNode NewBlock(BlockKind kind) => new() { Kind = kind, Name = kind.ToString() };

    private static BlockConnection Connect(BlockNode source, string sourcePort, BlockNode target, string targetPort)
        => new()
        {
            SourceBlockId = source.Id,
            SourcePort = sourcePort,
            TargetBlockId = target.Id,
            TargetPort = targetPort
        };

    private static BlockProject Project(List<BlockNode> blocks, List<BlockConnection> connections)
        => new() { Blocks = blocks, Connections = connections };
}

public sealed class ProjectValidatorTests
{
    private readonly ProjectValidator _validator = new();

    [Fact]
    public void Duplicate_driver_for_same_input_is_rejected()
    {
        var first = new BlockNode { Kind = BlockKind.Input };
        var second = new BlockNode { Kind = BlockKind.Input };
        var target = new BlockNode { Kind = BlockKind.And };
        var project = new BlockProject
        {
            Blocks = [first, second, target],
            Connections =
            [
                Connect(first, target, "in1"),
                Connect(second, target, "in1")
            ]
        };

        var issues = _validator.Validate(project);

        Assert.Contains(issues, issue => issue.Code == "CON007");
    }

    [Fact]
    public void Duplicate_block_ids_are_rejected()
    {
        var id = Guid.NewGuid();
        var project = new BlockProject
        {
            Blocks =
            [
                new BlockNode { Id = id, Kind = BlockKind.Input },
                new BlockNode { Id = id, Kind = BlockKind.Output }
            ]
        };

        var issues = _validator.Validate(project);

        Assert.Contains(issues, issue => issue.Code == "BLK001");
    }

    [Fact]
    public void Block_catalog_defines_expected_boolean_ports()
    {
        var and = BlockDefinitionCatalog.Get(BlockKind.And);

        Assert.Equal(2, and.Inputs.Count);
        Assert.Single(and.Outputs);
        Assert.All(and.Inputs, port => Assert.Equal(BlockDataType.Boolean, port.DataType));
        Assert.Equal("out", and.Outputs[0].Id);
    }

    private static BlockConnection Connect(BlockNode source, BlockNode target, string targetPort)
        => new()
        {
            SourceBlockId = source.Id,
            SourcePort = "out",
            TargetBlockId = target.Id,
            TargetPort = targetPort
        };
}
