namespace Logix.Core.Models;

public enum BlockKind
{
    Input, Output, And, Or, Not, TimerOnDelay, Counter,
    RealConstant, RealOutput, Add, Subtract, Multiply, Divide,
    GreaterThan, GreaterOrEqual, LessThan, LessOrEqual, Equal, NotEqual,
    IntegerConstant, IntegerOutput, IntegerAdd, IntegerSubtract, IntegerMultiply, IntegerDivide,
    IntegerGreaterThan, IntegerGreaterOrEqual, IntegerLessThan, IntegerLessOrEqual, IntegerEqual, IntegerNotEqual,
    RealInput, IntegerInput,
    BooleanTagRead, BooleanTagWrite,
    IntegerTagRead, IntegerTagWrite,
    RealTagRead, RealTagWrite
}
