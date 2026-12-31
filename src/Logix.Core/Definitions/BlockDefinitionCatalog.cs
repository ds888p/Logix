using Logix.Core.Models;

namespace Logix.Core.Definitions;

/// <summary>
/// The single source of truth for block ports and data types.
/// Keep this assembly independent of WPF and hardware-specific code.
/// </summary>
public static class BlockDefinitionCatalog
{
    private static readonly IReadOnlyDictionary<BlockKind, BlockDefinition> Definitions =
        new Dictionary<BlockKind, BlockDefinition>
        {
            [BlockKind.Input] = new(BlockKind.Input, "Digital Input",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Output] = new(BlockKind.Output, "Digital Output",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean)
            ]),
            [BlockKind.And] = new(BlockKind.And, "AND",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Or] = new(BlockKind.Or, "OR",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Not] = new(BlockKind.Not, "NOT",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.TimerOnDelay] = new(BlockKind.TimerOnDelay, "On-delay Timer",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "Q", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.Counter] = new(BlockKind.Counter, "Counter",
            [
                Port("cu", "CU", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("r", "R", BlockPortDirection.Input, BlockDataType.Boolean),
                Port("out", "Q", BlockPortDirection.Output, BlockDataType.Boolean)
            ]),
            [BlockKind.RealInput] = new(BlockKind.RealInput, "Real Input",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.IntegerInput] = new(BlockKind.IntegerInput, "Integer Input",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Integer)
            ]),
            [BlockKind.RealConstant] = new(BlockKind.RealConstant, "Real Constant",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.RealOutput] = new(BlockKind.RealOutput, "Real Output",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Real)
            ]),
            [BlockKind.Add] = new(BlockKind.Add, "ADD",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Real),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Real),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.Subtract] = new(BlockKind.Subtract, "SUB",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Real),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Real),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.Multiply] = new(BlockKind.Multiply, "MUL",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Real),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Real),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.Divide] = new(BlockKind.Divide, "DIV",
            [
                Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Real),
                Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Real),
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Real)
            ]),
            [BlockKind.GreaterThan] = Comparison(BlockKind.GreaterThan, ">"),
            [BlockKind.GreaterOrEqual] = Comparison(BlockKind.GreaterOrEqual, ">="),
            [BlockKind.LessThan] = Comparison(BlockKind.LessThan, "<"),
            [BlockKind.LessOrEqual] = Comparison(BlockKind.LessOrEqual, "<="),
            [BlockKind.Equal] = Comparison(BlockKind.Equal, "="),
            [BlockKind.NotEqual] = Comparison(BlockKind.NotEqual, "<>"),
            [BlockKind.IntegerConstant] = new(BlockKind.IntegerConstant, "Integer Constant",
            [
                Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Integer)
            ]),
            [BlockKind.IntegerOutput] = new(BlockKind.IntegerOutput, "Integer Output",
            [
                Port("in", "IN", BlockPortDirection.Input, BlockDataType.Integer)
            ]),
            [BlockKind.IntegerAdd] = IntegerArithmetic(BlockKind.IntegerAdd, "IADD"),
            [BlockKind.IntegerSubtract] = IntegerArithmetic(BlockKind.IntegerSubtract, "ISUB"),
            [BlockKind.IntegerMultiply] = IntegerArithmetic(BlockKind.IntegerMultiply, "IMUL"),
            [BlockKind.IntegerDivide] = IntegerArithmetic(BlockKind.IntegerDivide, "IDIV"),
            [BlockKind.IntegerGreaterThan] = IntegerComparison(BlockKind.IntegerGreaterThan, "I>"),
            [BlockKind.IntegerGreaterOrEqual] = IntegerComparison(BlockKind.IntegerGreaterOrEqual, "I>="),
            [BlockKind.IntegerLessThan] = IntegerComparison(BlockKind.IntegerLessThan, "I<"),
            [BlockKind.IntegerLessOrEqual] = IntegerComparison(BlockKind.IntegerLessOrEqual, "I<="),
            [BlockKind.IntegerEqual] = IntegerComparison(BlockKind.IntegerEqual, "I="),
            [BlockKind.IntegerNotEqual] = IntegerComparison(BlockKind.IntegerNotEqual, "I<>"),
            [BlockKind.BooleanTagRead] = TagRead(BlockKind.BooleanTagRead, "Read BOOL", BlockDataType.Boolean),
            [BlockKind.BooleanTagWrite] = TagWrite(BlockKind.BooleanTagWrite, "Write BOOL", BlockDataType.Boolean),
            [BlockKind.IntegerTagRead] = TagRead(BlockKind.IntegerTagRead, "Read INT", BlockDataType.Integer),
            [BlockKind.IntegerTagWrite] = TagWrite(BlockKind.IntegerTagWrite, "Write INT", BlockDataType.Integer),
            [BlockKind.RealTagRead] = TagRead(BlockKind.RealTagRead, "Read REAL", BlockDataType.Real),
            [BlockKind.RealTagWrite] = TagWrite(BlockKind.RealTagWrite, "Write REAL", BlockDataType.Real)
        };

    public static IReadOnlyCollection<BlockDefinition> All => Definitions.Values.ToArray();

    public static bool TryGet(BlockKind kind, out BlockDefinition definition) =>
        Definitions.TryGetValue(kind, out definition!);

    public static BlockDefinition Get(BlockKind kind) =>
        Definitions.TryGetValue(kind, out var definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown block kind.");


    private static BlockDefinition TagRead(BlockKind kind, string name, BlockDataType type) =>
        new(kind, name, [Port("out", "OUT", BlockPortDirection.Output, type)]);

    private static BlockDefinition TagWrite(BlockKind kind, string name, BlockDataType type) =>
        new(kind, name, [Port("in", "IN", BlockPortDirection.Input, type)]);

    private static BlockDefinition IntegerArithmetic(BlockKind kind, string name) =>
        new(kind, name,
        [
            Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Integer),
            Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Integer),
            Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Integer)
        ]);

    private static BlockDefinition IntegerComparison(BlockKind kind, string name) =>
        new(kind, name,
        [
            Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Integer),
            Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Integer),
            Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
        ]);

    private static BlockDefinition Comparison(BlockKind kind, string name) =>
        new(kind, name,
        [
            Port("in1", "IN 1", BlockPortDirection.Input, BlockDataType.Real),
            Port("in2", "IN 2", BlockPortDirection.Input, BlockDataType.Real),
            Port("out", "OUT", BlockPortDirection.Output, BlockDataType.Boolean)
        ]);

    private static BlockPortDefinition Port(
        string id,
        string displayName,
        BlockPortDirection direction,
        BlockDataType dataType) =>
        new(id, displayName, direction, dataType);
}
