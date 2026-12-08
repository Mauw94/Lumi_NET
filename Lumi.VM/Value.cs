using System.Runtime.InteropServices;
using Lumi.Bytecode.Constants;
using Lumi.VM.Heap;

namespace Lumi.VM;

/// <summary>
/// Represents a VM value as a tagged union in 16 bytes: an 8-byte number, a 4-byte payload and a 4-byte kind.
/// Every push, pop, variable access and list element copies one of these, so its size matters.
/// <list type="bullet">
/// <item><see cref="ValueKind.Number"/>: the number is in <c>_number</c>.</item>
/// <item><see cref="ValueKind.Boolean"/>: the payload is 1 for true and 0 for false.</item>
/// <item><see cref="ValueKind.HeapObject"/>: the payload is the heap handle id.</item>
/// <item><see cref="ValueKind.Reference"/>: a closure cell; the payload is the heap handle id of the cell.
/// Giving cells their own kind lets the VM tell a captured variable from an ordinary heap value without a heap lookup.</item>
/// </list>
/// Fields that do not belong to the kind are zero, so <see cref="Number"/> is 0 for non-numbers, as before.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct Value : IEquatable<Value>
{
    private readonly double _number;
    private readonly int _payload;

    public ValueKind Kind { get; }

    public double Number => _number;

    public bool Bool => Kind == ValueKind.Boolean && _payload != 0;

    public HeapHandle? HeapHandle => IsHeapAllocated() ? new HeapHandle(_payload) : null;

    private Value(ValueKind kind, double number = 0, int payload = 0)
    {
        Kind = kind;
        _number = number;
        _payload = payload;
    }

    public static Value FromNumber(double n) => new(ValueKind.Number, number: n);
    public static Value FromBoolean(bool b) => new(ValueKind.Boolean, payload: b ? 1 : 0);
    public static Value Undefined() => new(ValueKind.Undefined);
    public static Value FromHeapObject(HeapHandle heapHandle) => new(ValueKind.HeapObject, payload: heapHandle.HandleId);

    /// <summary>
    /// A reference to a <see cref="HeapCellObject"/> that holds a captured variable.
    /// </summary>
    public static Value FromCell(HeapHandle cellHandle) => new(ValueKind.Reference, payload: cellHandle.HandleId);

    /// <summary>
    /// True for a closure cell created with <see cref="FromCell"/>. A tag check only, no heap access.
    /// </summary>
    public bool IsCell => Kind == ValueKind.Reference;

    /// <summary>
    /// Determines whether this Value refers to a heap object (including closure cells).
    /// If true, <see cref="GetRequiredHeapHandle"/> returns its handle.
    /// </summary>
    public bool IsHeapAllocated() => Kind is ValueKind.HeapObject or ValueKind.Reference;

    /// <summary>
    /// Returns the HeapHandle for this Value if it is heap-allocated, or throws an exception if it is not.
    /// </summary>
    /// <returns><see cref="HeapHandle"/></returns>
    public HeapHandle GetRequiredHeapHandle()
        => IsHeapAllocated() ? new HeapHandle(_payload) : throw VirtualMachineError.ValueNotHeapAllocated(Kind);

    public static Value ConstantToValue(Constant constant) => constant.Kind switch
    {
        ConstantKind.Number => FromNumber(constant.Number),
        ConstantKind.Boolean => FromBoolean(constant.Boolean),
        ConstantKind.Null => new(ValueKind.Null),
        ConstantKind.Undefined => new(ValueKind.Undefined),
        _ => throw VirtualMachineError.UnkownConstantKind(constant.Kind),
    };

    /// <summary>
    /// Formats a number the same way on every machine: whole numbers without a decimal point or exponent
    /// (so large puzzle answers print in full), other numbers with the invariant culture.
    /// </summary>
    public static string FormatNumber(double number)
    {
        if (Math.Abs(number) < 1e18 && number == Math.Floor(number))
            return ((long)number).ToString(System.Globalization.CultureInfo.InvariantCulture);

        return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public string PrintValue() => Kind switch
    {
        ValueKind.Number => FormatNumber(Number),
        ValueKind.Boolean => Bool.ToString(),
        ValueKind.Null => "null",
        ValueKind.Undefined => "undefined",
        _ => throw VirtualMachineError.UnkownValueKind(Kind),
    };

    /// <summary>
    /// Structural equality for VM values: numbers and booleans compare by value, heap values compare by handle.
    /// Strings are interned by the heap, so two equal strings share a handle and compare equal.
    /// </summary>
    public bool Equals(Value other)
        => Kind == other.Kind
            && _payload == other._payload
            && _number.Equals(other._number);

    public override bool Equals(object? obj) => obj is Value other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, _number, _payload);

    public static bool operator ==(Value left, Value right) => left.Equals(right);

    public static bool operator !=(Value left, Value right) => !left.Equals(right);
}
