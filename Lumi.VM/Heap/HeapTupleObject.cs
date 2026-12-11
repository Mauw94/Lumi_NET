namespace Lumi.VM.Heap;

/// <summary>
/// An immutable tuple such as <c>(row, col)</c>.
/// Tuples are interned by <see cref="HeapManager.InternTuple"/>, like strings: two tuples with equal items share one
/// handle. That makes <c>==</c>, map keys and set membership work by value without a special comparer.
/// </summary>
internal sealed class HeapTupleObject : HeapObject
{
    public HeapTupleObject(Value[] items)
    {
        Items = items;
    }

    /// <summary>The items. Never changed after the tuple is created, because the intern table hashes them.</summary>
    public Value[] Items { get; }

    public override ValueKind Kind => ValueKind.Tuple;

    public override string PrintValue() => "(" + string.Join(", ", Items.Select(static v => v.PrintValue())) + ")";

    internal override void VisitReferences(Action<Value> visitValue)
    {
        foreach (var item in Items)
        {
            visitValue(item);
        }
    }
}
