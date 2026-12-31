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
    public void Real_constants_can_be_added_and_sent_to_real_output()
    {
        var first = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 12.5 };
        var second = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 5 };
        var add = NewBlock(BlockKind.Add);
        var output = NewBlock(BlockKind.RealOutput);
        var project = Project(
            [first, second, add, output],
            [
                Connect(first, "out", add, "in1"),
                Connect(second, "out", add, "in2"),
                Connect(add, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(17.5, result.NumericValues[(add.Id, "out")]);
        Assert.Equal(17.5, result.NumericOutputValues[output.Id]);
    }

    [Fact]
    public void Real_arithmetic_supports_subtract_multiply_and_divide()
    {
        var a = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 20 };
        var b = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 4 };
        var subtract = NewBlock(BlockKind.Subtract);
        var multiply = NewBlock(BlockKind.Multiply);
        var divide = NewBlock(BlockKind.Divide);
        var output = NewBlock(BlockKind.RealOutput);
        var project = Project(
            [a, b, subtract, multiply, divide, output],
            [
                Connect(a, "out", subtract, "in1"),
                Connect(b, "out", subtract, "in2"),
                Connect(subtract, "out", multiply, "in1"),
                Connect(b, "out", multiply, "in2"),
                Connect(multiply, "out", divide, "in1"),
                Connect(b, "out", divide, "in2"),
                Connect(divide, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(16, result.NumericValues[(subtract.Id, "out")]);
        Assert.Equal(64, result.NumericValues[(multiply.Id, "out")]);
        Assert.Equal(16, result.NumericOutputValues[output.Id]);
    }

    [Fact]
    public void Division_by_zero_is_reported()
    {
        var numerator = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 10 };
        var denominator = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 0 };
        var divide = NewBlock(BlockKind.Divide);
        var project = Project(
            [numerator, denominator, divide],
            [
                Connect(numerator, "out", divide, "in1"),
                Connect(denominator, "out", divide, "in2")
            ]);

        var result = _engine.Execute(project);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("NUM002:"));
    }

    [Theory]
    [InlineData(BlockKind.GreaterThan, 7d, 3d, true)]
    [InlineData(BlockKind.GreaterOrEqual, 3d, 3d, true)]
    [InlineData(BlockKind.LessThan, 2d, 3d, true)]
    [InlineData(BlockKind.LessOrEqual, 3d, 3d, true)]
    [InlineData(BlockKind.Equal, 3d, 3d, true)]
    [InlineData(BlockKind.NotEqual, 7d, 3d, true)]
    [InlineData(BlockKind.GreaterThan, 2d, 3d, false)]
    public void Numeric_comparisons_produce_boolean_values(
        BlockKind comparisonKind, double leftValue, double rightValue, bool expected)
    {
        var left = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = leftValue };
        var right = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = rightValue };
        var comparison = NewBlock(comparisonKind);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [left, right, comparison, output],
            [
                Connect(left, "out", comparison, "in1"),
                Connect(right, "out", comparison, "in2"),
                Connect(comparison, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.Values[(comparison.Id, "out")]);
        Assert.Equal(expected, result.OutputValues[output.Id]);
    }

    [Fact]
    public void Numeric_comparison_can_feed_boolean_logic()
    {
        var left = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 8 };
        var right = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 5 };
        var comparison = NewBlock(BlockKind.GreaterThan);
        var enabled = NewBlock(BlockKind.Input);
        var and = NewBlock(BlockKind.And);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [left, right, comparison, enabled, and, output],
            [
                Connect(left, "out", comparison, "in1"),
                Connect(right, "out", comparison, "in2"),
                Connect(comparison, "out", and, "in1"),
                Connect(enabled, "out", and, "in2"),
                Connect(and, "out", output, "in")
            ]);

        var result = _engine.Execute(project, new Dictionary<Guid, bool> { [enabled.Id] = true });

        Assert.True(result.Succeeded);
        Assert.True(result.OutputValues[output.Id]);
    }

    [Fact]
    public void Integer_constants_support_arithmetic_and_integer_output()
    {
        var first = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 9000000000 };
        var second = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 125 };
        var add = NewBlock(BlockKind.IntegerAdd);
        var subtract = NewBlock(BlockKind.IntegerSubtract);
        var output = NewBlock(BlockKind.IntegerOutput);
        var project = Project(
            [first, second, add, subtract, output],
            [
                Connect(first, "out", add, "in1"),
                Connect(second, "out", add, "in2"),
                Connect(add, "out", subtract, "in1"),
                Connect(second, "out", subtract, "in2"),
                Connect(subtract, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(9000000125, result.IntegerValues[(add.Id, "out")]);
        Assert.Equal(9000000000, result.IntegerOutputValues[output.Id]);
    }

    [Fact]
    public void Integer_arithmetic_supports_multiply_and_divide()
    {
        var first = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 12 };
        var second = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 4 };
        var multiply = NewBlock(BlockKind.IntegerMultiply);
        var divide = NewBlock(BlockKind.IntegerDivide);
        var output = NewBlock(BlockKind.IntegerOutput);
        var project = Project(
            [first, second, multiply, divide, output],
            [
                Connect(first, "out", multiply, "in1"),
                Connect(second, "out", multiply, "in2"),
                Connect(multiply, "out", divide, "in1"),
                Connect(second, "out", divide, "in2"),
                Connect(divide, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(48, result.IntegerValues[(multiply.Id, "out")]);
        Assert.Equal(12, result.IntegerOutputValues[output.Id]);
    }

    [Theory]
    [InlineData(BlockKind.IntegerGreaterThan, 8L, 5L, true)]
    [InlineData(BlockKind.IntegerGreaterOrEqual, 5L, 5L, true)]
    [InlineData(BlockKind.IntegerLessThan, 2L, 5L, true)]
    [InlineData(BlockKind.IntegerLessOrEqual, 5L, 5L, true)]
    [InlineData(BlockKind.IntegerEqual, 5L, 5L, true)]
    [InlineData(BlockKind.IntegerNotEqual, 8L, 5L, true)]
    public void Integer_comparisons_produce_boolean_signals(
        BlockKind kind, long leftValue, long rightValue, bool expected)
    {
        var left = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = leftValue };
        var right = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = rightValue };
        var comparison = NewBlock(kind);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [left, right, comparison, output],
            [
                Connect(left, "out", comparison, "in1"),
                Connect(right, "out", comparison, "in2"),
                Connect(comparison, "out", output, "in")
            ]);

        var result = _engine.Execute(project);

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.OutputValues[output.Id]);
    }

    [Fact]
    public void Integer_division_by_zero_is_reported()
    {
        var numerator = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 10 };
        var denominator = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 0 };
        var divide = NewBlock(BlockKind.IntegerDivide);
        var project = Project(
            [numerator, denominator, divide],
            [
                Connect(numerator, "out", divide, "in1"),
                Connect(denominator, "out", divide, "in2")
            ]);

        var result = _engine.Execute(project);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("INT002:"));
    }

    [Fact]
    public void Integer_overflow_is_reported()
    {
        var first = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = long.MaxValue };
        var second = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 1 };
        var add = NewBlock(BlockKind.IntegerAdd);
        var result = _engine.Execute(Project(
            [first, second, add],
            [
                Connect(first, "out", add, "in1"),
                Connect(second, "out", add, "in2")
            ]));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("INT003:"));
    }

    [Fact]
    public void Real_input_can_be_changed_between_simulation_runs()
    {
        var input = NewBlock(BlockKind.RealInput);
        var scale = new BlockNode { Kind = BlockKind.RealConstant, NumericValue = 2.5 };
        var multiply = NewBlock(BlockKind.Multiply);
        var output = NewBlock(BlockKind.RealOutput);
        var project = Project(
            [input, scale, multiply, output],
            [
                Connect(input, "out", multiply, "in1"),
                Connect(scale, "out", multiply, "in2"),
                Connect(multiply, "out", output, "in")
            ]);

        var first = _engine.Execute(project, realInputs: new Dictionary<Guid, double> { [input.Id] = 4 });
        var second = _engine.Execute(project, realInputs: new Dictionary<Guid, double> { [input.Id] = 6 });

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(10, first.NumericOutputValues[output.Id]);
        Assert.Equal(15, second.NumericOutputValues[output.Id]);
    }

    [Fact]
    public void Non_finite_real_input_is_rejected()
    {
        var input = NewBlock(BlockKind.RealInput);
        var result = _engine.Execute(Project([input], []),
            realInputs: new Dictionary<Guid, double> { [input.Id] = double.NaN });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.StartsWith("NUM001:"));
    }

    [Fact]
    public void Integer_input_can_feed_arithmetic_and_comparison_logic()
    {
        var input = NewBlock(BlockKind.IntegerInput);
        var threshold = new BlockNode { Kind = BlockKind.IntegerConstant, IntegerValue = 10 };
        var comparison = NewBlock(BlockKind.IntegerGreaterThan);
        var output = NewBlock(BlockKind.Output);
        var project = Project(
            [input, threshold, comparison, output],
            [
                Connect(input, "out", comparison, "in1"),
                Connect(threshold, "out", comparison, "in2"),
                Connect(comparison, "out", output, "in")
            ]);

        var low = _engine.Execute(project, integerInputs: new Dictionary<Guid, long> { [input.Id] = 8 });
        var high = _engine.Execute(project, integerInputs: new Dictionary<Guid, long> { [input.Id] = 12 });

        Assert.True(low.Succeeded);
        Assert.True(high.Succeeded);
        Assert.False(low.OutputValues[output.Id]);
        Assert.True(high.OutputValues[output.Id]);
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
    public void Valid_io_tag_names_are_accepted()
    {
        var project = new BlockProject
        {
            Blocks =
            [
                new BlockNode { Kind = BlockKind.Input, TagName = "Start_Button" },
                new BlockNode { Kind = BlockKind.Output, TagName = "Motor1" },
                new BlockNode { Kind = BlockKind.RealInput, TagName = "_Temperature2" }
            ]
        };

        Assert.DoesNotContain(_validator.Validate(project), issue => issue.Code.StartsWith("TAG"));
    }

    [Theory]
    [InlineData("2Motor")]
    [InlineData("Motor-Run")]
    [InlineData("Motor Run")]
    [InlineData("Motor.Run")]
    public void Invalid_io_tag_names_are_rejected(string tagName)
    {
        var project = new BlockProject
        {
            Blocks = [new BlockNode { Kind = BlockKind.Output, TagName = tagName }]
        };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG001");
    }

    [Fact]
    public void Duplicate_io_tag_names_are_rejected_case_insensitively()
    {
        var project = new BlockProject
        {
            Blocks =
            [
                new BlockNode { Kind = BlockKind.Input, Name = "Start input", TagName = "Start" },
                new BlockNode { Kind = BlockKind.Output, Name = "Start output", TagName = "start" }
            ]
        };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG002");
    }

    [Fact]
    public void Valid_project_tags_support_all_data_types()
    {
        var project = new BlockProject
        {
            Tags =
            [
                new ProjectTag { Name = "RunCommand", DataType = BlockDataType.Boolean, InitialBooleanValue = true },
                new ProjectTag { Name = "BatchCount", DataType = BlockDataType.Integer, InitialIntegerValue = 42 },
                new ProjectTag { Name = "Temperature", DataType = BlockDataType.Real, InitialRealValue = 21.75, Description = "Tank temperature" }
            ]
        };

        Assert.DoesNotContain(_validator.Validate(project), issue => issue.Code.StartsWith("TAG"));
    }

    [Theory]
    [InlineData("3Speed")]
    [InlineData("Speed-Setpoint")]
    [InlineData("Speed Setpoint")]
    public void Invalid_project_tag_names_are_rejected(string name)
    {
        var project = new BlockProject { Tags = [new ProjectTag { Name = name }] };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG004");
    }

    [Fact]
    public void Project_tag_names_must_be_unique_case_insensitively()
    {
        var project = new BlockProject
        {
            Tags =
            [
                new ProjectTag { Name = "PumpRunning" },
                new ProjectTag { Name = "pumprunning" }
            ]
        };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG005");
    }

    [Fact]
    public void Non_finite_real_project_tag_initial_value_is_rejected()
    {
        var project = new BlockProject
        {
            Tags = [new ProjectTag { Name = "Setpoint", DataType = BlockDataType.Real, InitialRealValue = double.PositiveInfinity }]
        };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG007");
    }

    [Fact]
    public void Duplicate_project_tag_ids_are_rejected()
    {
        var id = Guid.NewGuid();
        var project = new BlockProject
        {
            Tags =
            [
                new ProjectTag { Id = id, Name = "First" },
                new ProjectTag { Id = id, Name = "Second" }
            ]
        };

        Assert.Contains(_validator.Validate(project), issue => issue.Code == "TAG003");
    }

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
