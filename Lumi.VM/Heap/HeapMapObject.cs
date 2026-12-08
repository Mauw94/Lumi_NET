using System.Runtime.InteropServices;

namespace Lumi.VM.Heap;

/// <summary>
/// A hash map from Lumi values to Lumi values.
/// Keys compare with <see cref="Value.Equals(Value)"/>: numbers and booleans by value, strings by content
/// (strings are interned, so equal strings share a handle) and other heap objects by reference.
/// Insertion order is preserved for <c>keys()</c>, <c>values()</c> and printing.
/// </summary>
/// <remarks>
/// Entries live in a list in insertion order, and a dictionary maps each key to its position. Removing a key
/// leaves a tombstone instead of shifting the list, so <see cref="Remove"/> is O(1). The list is compacted once
/// tombstones make up more than half of it.
/// </remarks>
internal sealed class HeapMapObject : HeapObject
{
    private const int MinTombstonesBeforeCompaction = 16;

    private readonly Dictionary<Value, int> _index = [];
    private readonly List<Entry> _entries = [];
    private int _tombstones;

    private record struct Entry(Value Key, Value Value, bool Removed);

    public override ValueKind Kind => ValueKind.Map;

    public int Count => _index.Count;

    public IEnumerable<KeyValuePair<Value, Value>> Entries
    {
        get
        {
            foreach (var entry in _entries)
            {
                if (!entry.Removed)
                    yield return new KeyValuePair<Value, Value>(entry.Key, entry.Value);
            }
        }
    }

    public IEnumerable<Value> Keys => Entries.Select(static entry => entry.Key);

    public IEnumerable<Value> Values => Entries.Select(static entry => entry.Value);

    public bool TryGet(Value key, out Value value)
    {
        if (_index.TryGetValue(key, out var position))
        {
            value = _entries[position].Value;
            return true;
        }

        value = default;
        return false;
    }

    public bool ContainsKey(Value key) => _index.ContainsKey(key);

    public void Set(Value key, Value value)
    {
        // One hash lookup for both the update and the insert case.
        ref var position = ref CollectionsMarshal.GetValueRefOrAddDefault(_index, key, out var exists);
        if (exists)
        {
            CollectionsMarshal.AsSpan(_entries)[position].Value = value;
            return;
        }

        position = _entries.Count;
        _entries.Add(new Entry(key, value, Removed: false));
    }

    public bool Remove(Value key)
    {
        if (!_index.Remove(key, out var position))
            return false;

        // Clear the key and value so the tombstone keeps nothing alive.
        _entries[position] = new Entry(default, default, Removed: true);
        _tombstones++;

        if (_tombstones >= MinTombstonesBeforeCompaction && _tombstones * 2 > _entries.Count)
            Compact();

        return true;
    }

    private void Compact()
    {
        var live = 0;
        var entries = CollectionsMarshal.AsSpan(_entries);
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i].Removed)
                continue;

            entries[live] = entries[i];
            _index[entries[live].Key] = live;
            live++;
        }

        _entries.RemoveRange(live, _entries.Count - live);
        _tombstones = 0;
    }

    public override string PrintValue() => "{" + string.Join(", ", Entries.Select(static e => $"{e.Key.PrintValue()}: {e.Value.PrintValue()}")) + "}";

    internal override void VisitReferences(Action<Value> visitValue)
    {
        foreach (var entry in _entries)
        {
            if (entry.Removed)
                continue;

            visitValue(entry.Key);
            visitValue(entry.Value);
        }
    }
}
