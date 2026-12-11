namespace Lumi.VM.Heap;

/// <summary>
/// A set of Lumi values, created with <c>Set.create()</c> or <c>Set.from(list)</c>.
/// Elements compare like map keys: numbers and booleans by value, strings and tuples by content (both are interned),
/// other heap objects by reference. Insertion order is kept for <c>values()</c>, for-in loops and printing.
/// </summary>
/// <remarks>
/// Stored as a <see cref="HeapMapObject"/> whose values are unused, which reuses its O(1) add, lookup and removal.
/// That inner map is a plain .NET object, never allocated on the Lumi heap on its own.
/// </remarks>
internal sealed class HeapSetObject : HeapObject
{
    private readonly HeapMapObject _items = new();

    public override ValueKind Kind => ValueKind.Set;

    public int Count => _items.Count;

    public IEnumerable<Value> Items => _items.Keys;

    /// <summary>Adds <paramref name="item"/>; returns false if it was already in the set.</summary>
    public bool Add(Value item)
    {
        if (_items.ContainsKey(item))
            return false;

        _items.Set(item, default);
        return true;
    }

    public bool Contains(Value item) => _items.ContainsKey(item);

    public bool Remove(Value item) => _items.Remove(item);

    public override string PrintValue() => "{" + string.Join(", ", Items.Select(static v => v.PrintValue())) + "}";

    internal override void VisitReferences(Action<Value> visitValue)
    {
        foreach (var item in Items)
        {
            visitValue(item);
        }
    }
}
