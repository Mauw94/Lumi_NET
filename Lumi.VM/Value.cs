using Lumi.Bytecode.Constants;
using Lumi.VM.Heap;

namespace Lumi.VM;

/// <summary>
/// Represents a VM value as a tagged union. Storing Value as a readonly struct means every
/// stack push is an inline copy into the List backing array — no heap allocation, no GC pressure.
/// Only the payload field matching Kind carries a meaningful value; all others are at their default.
/// </summary>
internal readonly struct Value : IEquatable<Value>
{
    public ValueKind Kind { get; }

    // Payload fields — only the one matching Kind is populated.
    public double Number { get; }
    public bool Bool { get; }
    public HeapHandle? HeapHandle { get; }

    private Value(
        ValueKind kind,
        double number = 0,
        bool b = false,
        HeapHandle? heapHandle = null)
    {
        Kind = kind;
        Number = number;
        Bool = b;
        HeapHandle = heapHandle;
    }

    public static Value FromNumber(double n) => new(ValueKind.Number, number: n);
    public static Value FromBoolean(bool b) => new(ValueKind.Boolean, b: b);
    public static Value Undefined() => new(ValueKind.Undefined);
    public static Value FromHeapObject(HeapHandle heapHandle) => new(ValueKind.HeapObject, heapHandle: heapHandle);

    /// <summary>
    /// Determines whether this Value represents a heap-allocated object. If true, the HeapHandle field contains
    /// a valid reference to the heap-allocated object.
    /// </summary>
    public bool IsHeapAllocated() => HeapHandle is not null;

    /// <summary>
    /// Returns the HeapHandle for this Value if it is heap-allocated, or throws an exception if it is not. 
    /// </summary>
    /// <returns><see cref="HeapHandle"/></returns>
    public HeapHandle GetRequiredHeapHandle() => HeapHandle ?? throw VirtualMachineError.ValueNotHeapAllocated(Kind);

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
            && Number.Equals(other.Number)
            && Bool == other.Bool
            && HeapHandle == other.HeapHandle;

    public override bool Equals(object? obj) => obj is Value other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, Number, Bool, HeapHandle);

    public static bool operator ==(Value left, Value right) => left.Equals(right);

    public static bool operator !=(Value left, Value right) => !left.Equals(right);
}
