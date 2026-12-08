namespace Lumi.VM.Heap;

/// <summary>
/// A hash map from Lumi values to Lumi values.
/// Keys compare with <see cref="Value.Equals(Value)"/>: numbers and booleans by value, strings by content
/// (strings are interned, so equal strings share a handle) and other heap objects by reference.
/// Insertion order is preserved for <c>keys()</c>, <c>values()</c> and printing.
/// </summary>
internal sealed class HeapMapObject : HeapObject
{
    private readonly Dictionary<Value, Value> _entries = [];
    private readonly List<Value> _order = [];

    public override ValueKind Kind => ValueKind.Map;

    public int Count => _entries.Count;

    public IEnumerable<KeyValuePair<Value, Value>> Entries
        => _order.Select(key => new KeyValuePair<Value, Value>(key, _entries[key]));

    public IEnumerable<Value> Keys => _order;

    public IEnumerable<Value> Values => _order.Select(key => _entries[key]);

    public bool TryGet(Value key, out Value value) => _entries.TryGetValue(key, out value);

    public bool ContainsKey(Value key) => _entries.ContainsKey(key);

    public void Set(Value key, Value value)
    {
        if (!_entries.ContainsKey(key))
            _order.Add(key);

        _entries[key] = value;
    }

    public bool Remove(Value key)
    {
        if (!_entries.Remove(key))
            return false;

        _order.Remove(key);
        return true;
    }

    public override string PrintValue() => "{" + string.Join(", ", Entries.Select(static e => $"{e.Key.PrintValue()}: {e.Value.PrintValue()}")) + "}";

    internal override void VisitReferences(Action<Value> visitValue)
    {
        foreach (var (key, value) in _entries)
        {
            visitValue(key);
            visitValue(value);
        }
    }
}
