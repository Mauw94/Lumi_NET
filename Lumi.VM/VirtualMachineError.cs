using Lumi.Bytecode.Constants;
using Lumi.Bytecode.Instructions;

namespace Lumi.VM;

/// <summary>
/// Represents errors that occur during the execution of a virtual machine.
/// </summary>
/// <param name="message">The error message that describes the reason for the exception.</param>
/// <summary>A runtime error in a Lumi program (bad index, failed assertion, ...): reported to the user without a .NET stack trace.</summary>
public sealed class VirtualMachineError(string message) : Exception(message)
{
    internal static VirtualMachineError InvalidValueTypes(Value a, Value b, string operation)
        => new($"Invalid value types for operation '{operation}': {a.Kind} and {b.Kind}");

    internal static VirtualMachineError InvalidUnaryOperation(Value value, string operation)
        => new($"Invalid value type for unary operation '{operation}': {value.Kind}");

    internal static VirtualMachineError StackUnderflow() => new("Stack contains no values to pop.");

    internal static VirtualMachineError StackOverflow() => new("Stack overflow: maximum stack size exceeded.");

    internal static VirtualMachineError AssertionFailed(string detail) => new($"Assertion failed: {detail}");

    internal static VirtualMachineError TupleIsImmutable() => new("Tuples cannot be changed. Build a new tuple instead.");

    internal static VirtualMachineError NotIterable(ValueKind kind)
        => new($"A for-in loop needs a list, string, map, set or tuple, not {kind}.");

    internal static VirtualMachineError CallDepthExceeded(int maxDepth)
        => new($"Stack overflow: more than {maxDepth} nested function calls. Check for recursion without a base case.");

    internal static VirtualMachineError InvalidPeekOffset() => new("Offset must be non-negative and less than the stack size.");

    internal static VirtualMachineError UnkownConstantKind(ConstantKind kind) => new($"Unknown constant kind: {kind}");

    internal static VirtualMachineError UnkownValueKind(ValueKind kind) => new($"Unknown value kind: {kind}");

    internal static VirtualMachineError UndefinedVariable(int slot) => new($"Undefined variable at slot {slot}.");

    internal static Exception InvalidJumpCondition(Value condition) => new($"Invalid jump condition: expected a boolean value but got {condition.Kind}.");

    internal static VirtualMachineError UndefinedFunction(string functionName) => new($"Undefined function: {functionName}");

    internal static VirtualMachineError InvalidFunctionCall(string message) => new($"Invalid function call: {message}");
    internal static VirtualMachineError ValueNotCallable(ValueKind kind) => new($"Cannot call a value of kind {kind}.");

    internal static VirtualMachineError ReturnWithoutCall() => new("Return instruction executed without a corresponding function call.");

    internal static VirtualMachineError InvalidArrayElementCount(int count) => new($"Array element count cannot be negative: {count}.");

    internal static VirtualMachineError IndexOutOfRange(int index, int length) => new($"Array index {index} is out of range for array of length {length}.");

    internal static VirtualMachineError IndexTargetNotArray(ValueKind kind) => new($"Cannot index into a value of kind {kind}. Expected an array.");

    internal static VirtualMachineError MissingStringOperand(InstructionKind kind) => new($"Instruction {kind} is missing a string operand.");

    internal static VirtualMachineError UnknownListMethod(string methodName) => new($"Unknown list method: {methodName}.");

    internal static VirtualMachineError ListMethodTargetNotArray(ValueKind kind) => new($"List method target must be an array, got {kind}.");

    internal static VirtualMachineError ListMethodArgumentCountMismatch(string methodName, int expected, int actual)
        => new($"List method '{methodName}' expects {expected} argument(s) but got {actual}.");

    internal static VirtualMachineError MethodArgumentCountMismatch(string methodName, int expected, int actual)
        => new($"Method '{methodName}' expects {expected} argument(s) but got {actual}.");

    internal static VirtualMachineError UnknownPreludeGlobal(string name) => new($"Unknown prelude global: {name}.");

    internal static VirtualMachineError UnknownPreludeMethod(string preludeName, string methodName) => new($"Prelude global '{preludeName}' does not contain method '{methodName}'.");

    internal static VirtualMachineError PreludeMethodIoFailure(string preludeName, string methodName, Exception innerException)
        => new($"Prelude global '{preludeName}' method '{methodName}' failed: {innerException.Message}");

    internal static VirtualMachineError MethodArgumentTypeMismatch(string methodName, int parameterIndex, ValueKind expected, ValueKind actual)
        => new($"Method '{methodName}' argument {parameterIndex + 1} expects {expected} but got {actual}.");

    internal static VirtualMachineError UndefinedStruct(string structName) => new($"Undefined struct: {structName}.");

    internal static VirtualMachineError FieldAccessTargetNotStruct(ValueKind kind) => new($"Field access target must be a struct, got {kind}.");

    internal static VirtualMachineError UnknownStructField(string fieldName) => new($"Unknown struct field: {fieldName}.");

    internal static VirtualMachineError UnknownStructMethod(string structName, string methodName) => new($"Struct '{structName}' does not contain method '{methodName}'.");

    internal static VirtualMachineError MethodTargetNotSupported(string methodName, ValueKind kind) => new($"Method '{methodName}' is not supported on values of kind {kind}.");

    internal static VirtualMachineError StructConstructorArgumentCountMismatch(string structName, int maxExpected, int actual)
        => new($"Struct '{structName}' constructor accepts up to {maxExpected} argument(s) but got {actual}.");

    internal static VirtualMachineError ValueNotHeapAllocated(ValueKind kind) => new($"Value of kind {kind} is not heap-allocated and does not have a valid heap handle.");
    internal static VirtualMachineError MissingClosureEnvironment() => new("Closure capture access requires an active closure environment.");
    internal static VirtualMachineError InvalidCaptureIndex(int index, int count) => new($"Capture index {index} is out of range for environment of size {count}.");
    internal static VirtualMachineError CaptureTargetNotCell(ValueKind kind) => new($"Captured value must be backed by a reference cell, got {kind}.");
    internal static VirtualMachineError UnknownStringMethod(string methodName) => new($"Unknown string method: {methodName}.");
    internal static VirtualMachineError UnknownMapMethod(string methodName) => new($"Unknown map method: {methodName}.");
    internal static VirtualMachineError UnknownSetMethod(string methodName) => new($"Unknown set method: {methodName}.");
    internal static VirtualMachineError UnknownTupleMethod(string methodName) => new($"Unknown tuple method: {methodName}.");
    internal static VirtualMachineError InvalidNumberFormat(string text) => new($"Cannot convert \"{text}\" to a number.");
    internal static VirtualMachineError InvalidIndexType(ValueKind kind) => new($"Index must be a number, got {kind}.");
    internal static VirtualMachineError IndexAssignmentNotSupported(ValueKind kind) => new($"Cannot assign by index into a value of kind {kind}.");
    internal static VirtualMachineError UndefinedFunctionDescriptor(int functionId) => new($"Undefined function descriptor id: {functionId}.");
}
