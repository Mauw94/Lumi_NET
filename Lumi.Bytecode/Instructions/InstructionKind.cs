namespace Lumi.Bytecode.Instructions;

/// <summary>
/// Specifies the set of instructions that a virtual machine can execute, including operations for arithmetic, control
/// flow, variable manipulation, and program management.
/// </summary>
/// <remarks>This enumeration defines the fundamental operations supported by the virtual machine, such as pushing
/// and popping values, performing arithmetic and comparison, managing variables, controlling program flow, and handling
/// function calls. Each member represents a distinct instruction that can be interpreted and executed by the virtual
/// machine. Use this enumeration to identify or implement the behavior of individual instructions when building or
/// extending a virtual machine.</remarks>
public enum InstructionKind
{
    // Notation: "pops a, b" means b was on top of the stack. Operand is the integer operand,
    // StringOperand the string operand; instructions without one leave it unset.

    /// <summary>Pushes constant number <c>Operand</c> from the constant pool.</summary>
    PushConst,

    /// <summary>Pops and discards the top value, e.g. the unused result of an expression statement.</summary>
    Pop,

    /// <summary>Pops a, b and pushes a + b. If either is a string, both are joined as text instead.</summary>
    Add,

    /// <summary>Pops a, b and pushes a - b.</summary>
    Sub,

    /// <summary>Pops a, b and pushes a * b.</summary>
    Mul,

    /// <summary>Pops a, b and pushes a / b (always a fraction: 7 / 2 is 3.5).</summary>
    Div,

    /// <summary>Pops a, b and pushes a % b.</summary>
    Mod,

    /// <summary>Reserved: not emitted by the code generator and ignored by the VM.</summary>
    Inc,

    /// <summary>Reserved: not emitted by the code generator and ignored by the VM.</summary>
    Dec,

    /// <summary>Pops a, b and pushes a == b: numbers, booleans, strings and tuples by value, other heap values by reference.</summary>
    Eq,

    /// <summary>Pops a, b and pushes a != b, with the same rules as <see cref="Eq"/>.</summary>
    Neq,

    /// <summary>Pops a, b and pushes a &lt; b (numbers).</summary>
    Lt,

    /// <summary>Pops a, b and pushes a &gt; b (numbers).</summary>
    Gt,

    /// <summary>Pops a, b and pushes a &lt;= b (numbers).</summary>
    Leq,

    /// <summary>Pops a, b and pushes a &gt;= b (numbers).</summary>
    Geq,

    /// <summary>Replaces the number on top of the stack with its negation.</summary>
    Negate,

    /// <summary>Replaces the boolean on top of the stack with its opposite.</summary>
    Not,

    /// <summary>Continues at instruction <c>Operand</c>.</summary>
    Jump,

    /// <summary>Pops a boolean and continues at instruction <c>Operand</c> if it is true.</summary>
    JumpIfTrue,

    /// <summary>Pops a boolean and continues at instruction <c>Operand</c> if it is false.</summary>
    JumpIfFalse,

    /// <summary>
    /// Calls the top-level function named <c>StringOperand</c>. Its arguments are on the stack; the function
    /// stores them in its own locals, and <see cref="Return"/> leaves the result on the stack.
    /// </summary>
    CallFn,

    /// <summary>
    /// Calls method <c>StringOperand</c> with <c>Operand</c> arguments. The receiver sits below the arguments.
    /// Lists, strings, maps, sets, tuples and prelude objects (<c>File</c>, <c>Map</c>, ...) run a standard library
    /// method; structs jump to their own method.
    /// </summary>
    CallMemberMethod,

    /// <summary>Pops the return value, returns to the caller's next instruction and pushes the value there.</summary>
    Return,

    /// <summary>Pushes the prelude object named <c>StringOperand</c>, such as <c>File</c>, <c>Map</c>, <c>Set</c> or <c>Math</c>.</summary>
    LoadPreludeGlobal,

    /// <summary>Pushes local variable <c>Operand</c> of the current function (relative to its base pointer).</summary>
    LoadVar,

    /// <summary>Pops a value into local variable <c>Operand</c> of the current function.</summary>
    StoreVar,

    /// <summary>Pushes variable slot <c>Operand</c>, counted from the bottom of the variable storage rather than the current function.</summary>
    LoadGlobal,

    /// <summary>Pops a value into variable slot <c>Operand</c>, counted from the bottom of the variable storage.</summary>
    StoreGlobal,

    /// <summary>
    /// Creates a struct of type <c>StringOperand</c> from the top <c>Operand</c> values (in field order) and pushes it.
    /// Fields without a value are <c>undefined</c>.
    /// </summary>
    NewStruct,

    /// <summary>Pops a struct and pushes its field <c>StringOperand</c>.</summary>
    LoadField,

    /// <summary>Pops a struct and a value, and stores the value in the struct's field <c>StringOperand</c>.</summary>
    StoreField,

    /// <summary>Pops <c>Operand</c> values and pushes them as one list, in source order.</summary>
    MakeArray,

    /// <summary>
    /// Pops a target and an index and pushes <c>target[index]</c>: a list item, a one-character string,
    /// a tuple item, or a map value (<c>undefined</c> for a missing key).
    /// </summary>
    IndexArray,

    /// <summary>Pops a target, an index and a value, and stores <c>target[index] = value</c> in a list or map.</summary>
    StoreIndex,

    /// <summary>Pops a value and writes it to the output, followed by a newline.</summary>
    Print,

    /// <summary>Does nothing.</summary>
    Nop,

    /// <summary>Reserved: not emitted by the code generator and ignored by the VM; a program ends after its last instruction.</summary>
    Halt,

    /// <summary>
    /// Creates a closure for the function with descriptor id <c>Operand</c>, capturing the variables that
    /// descriptor lists, and pushes it.
    /// </summary>
    MakeClosure,

    /// <summary>Pushes captured variable <c>Operand</c> of the running closure.</summary>
    LoadCapture,

    /// <summary>Pops a value into captured variable <c>Operand</c> of the running closure; the outer function sees the change.</summary>
    StoreCapture,

    /// <summary>Calls the closure that sits below its <c>Operand</c> arguments on the stack.</summary>
    CallValue,

    /// <summary>Pops <c>Operand</c> values and pushes them as one tuple.</summary>
    MakeTuple,

    /// <summary>
    /// Replaces the value on top of the stack with something a for-in loop can walk by position:
    /// lists, strings and tuples stay as they are, maps become a list of their keys and sets a list of their elements.
    /// </summary>
    ToIterable,

    /// <summary>Replaces a list, string, tuple, map or set on top of the stack with its length.</summary>
    Length,
}
