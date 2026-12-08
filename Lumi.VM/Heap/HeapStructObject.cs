namespace Lumi.VM.Heap;

/// <summary>
/// A struct instance. Field values are stored in an array in declaration order; <see cref="FieldNames"/> is the
/// layout, shared by every instance of the same struct type. Sharing the layout array lets the VM cache a field's
/// index per instruction and recognise the same layout again with a reference comparison.
/// </summary>
internal sealed class HeapStructObject : HeapObject
{
    public HeapStructObject(string structName, string[] fieldNames, Value[] values)
    {
        if (fieldNames.Length != values.Length)
            throw new ArgumentException("A struct needs exactly one value per field.", nameof(values));

        StructName = structName;
        FieldNames = fieldNames;
        Values = values;
    }

    /// <summary>
    /// Creates a struct from name/value pairs, in the dictionary's order. Convenient for tests and tools;
    /// the VM uses the array constructor so instances of one type share a layout.
    /// </summary>
    public HeapStructObject(string structName, Dictionary<string, Value> fields)
        : this(structName, [.. fields.Keys], [.. fields.Values])
    {
    }

    public string StructName { get; }

    /// <summary>The field names in declaration order. Do not modify: the array is shared between instances.</summary>
    public string[] FieldNames { get; }

    /// <summary>The field values, at the same positions as <see cref="FieldNames"/>.</summary>
    public Value[] Values { get; }

    /// <summary>
    /// The fields as name/value pairs, in declaration order. Builds a new dictionary on each access;
    /// meant for printing and tests, not for the interpreter loop.
    /// </summary>
    public IReadOnlyDictionary<string, Value> Fields
    {
        get
        {
            var fields = new Dictionary<string, Value>(FieldNames.Length, StringComparer.Ordinal);
            for (var i = 0; i < FieldNames.Length; i++)
            {
                fields[FieldNames[i]] = Values[i];
            }

            return fields;
        }
    }

    /// <summary>Returns the position of <paramref name="fieldName"/>, or -1 if the struct has no such field.</summary>
    public int IndexOf(string fieldName) => Array.IndexOf(FieldNames, fieldName);

    public override ValueKind Kind => ValueKind.Struct;

    public override string PrintValue()
        => "{" + string.Join(", ", FieldNames.Select((name, i) => $"{name}: {Values[i].PrintValue()}")) + "}";

    internal override void VisitReferences(Action<Value> visitValue)
    {
        foreach (var value in Values)
        {
            visitValue(value);
        }
    }
}
