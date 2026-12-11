namespace Lumi.VM.Heap;

/// <summary>
/// Represents the heap of the virtual machine, which manages all heap-allocated objects.
/// </summary>
internal sealed class HeapManager
{
    private HeapObject[] _slots = [];
    private readonly Stack<int> _freeSlots = [];
    private readonly Dictionary<string, HeapHandle> _internedStrings = new(StringComparer.Ordinal);
    private readonly Dictionary<Value[], HeapHandle> _internedTuples = new(TupleItemsComparer.Instance);
    private readonly int _maxCapacity;
    private readonly Stack<HeapObject> _markStack = new();
    private readonly Action<Value> _markValue;

    /// <summary>
    /// After a collection at least 1/N of the slots should be free; otherwise the heap grows.
    /// </summary>
    private const int MinFreeFractionAfterCollection = 4;

    /// <summary>
    /// Creates a heap with <paramref name="capacity"/> slots.
    /// </summary>
    /// <param name="capacity">The initial number of slots.</param>
    /// <param name="maxCapacity">
    /// The number of slots the heap may grow to when a collection cannot free enough slots.
    /// Defaults to <paramref name="capacity"/>, which keeps the heap at a fixed size.
    /// </param>
    public HeapManager(int capacity = 1024, int? maxCapacity = null)
    {
        _slots = new HeapObject[capacity];
        _freeSlots = new Stack<int>(capacity);
        _maxCapacity = Math.Max(capacity, maxCapacity ?? capacity);
        _markValue = MarkValue;

        for (int i = capacity - 1; i >= 0; i--)
        {
            _freeSlots.Push(i);
        }
    }

    public int Capacity => _slots.Length;

    /// <summary>
    /// Doubles the slot array (bounded by the maximum capacity) and adds the new slots to the free list.
    /// </summary>
    /// <returns>True if the heap grew, false if it is already at its maximum capacity.</returns>
    private bool TryGrow()
    {
        var oldSize = _slots.Length;
        if (oldSize >= _maxCapacity)
            return false;

        var newSize = (int)Math.Min((long)Math.Max(oldSize, 1) * 2, _maxCapacity);
        Array.Resize(ref _slots, newSize);

        for (int i = newSize - 1; i >= oldSize; i--)
        {
            _freeSlots.Push(i);
        }

        return true;
    }

    /// <summary>
    /// Allocates a handle for the specified object in the heap.
    /// </summary>
    /// <remarks>If the heap has no available slots, an OutOfMemoryException is thrown. The returned handle
    /// can be used to reference the allocated object within the heap.</remarks>
    /// <param name="heapObject">The object to allocate in the heap. Cannot be null.</param>
    /// <returns>A handle representing the allocated object in the heap.</returns>
    public HeapHandle Allocate(HeapObject heapObject)
    {
        if (!_freeSlots.TryPop(out var slot))
        {
            if (!TryGrow() || !_freeSlots.TryPop(out slot))
                throw HeapError.OutOfMemory();
        }

        heapObject.IsMarked = false;
        _slots[slot] = heapObject;

        return new HeapHandle(slot);
    }

    /// <summary>
    /// Retrieves the heap-allocated object associated with the specified handle. If the handle is invalid or the slot is unallocated, an exception is thrown.
    /// </summary>
    /// <param name="handle">The handle of the object to retrieve.</param>
    /// <returns>The heap-allocated object associated with the specified handle.</returns>
    public T Get<T>(HeapHandle handle) where T : HeapObject
    {
        var obj = Get(handle);
        return obj as T ?? throw HeapError.DanglingReference();
    }

    private HeapObject Get(HeapHandle handle)
    {
        var id = handle.HandleId;
        if ((uint)id >= (uint)_slots.Length)
            throw HeapError.DanglingReference();

        return _slots[id] ?? throw HeapError.DanglingReference();
    }

    /// <summary>
    /// Returns a handle for the specified string, using string interning to ensure that identical strings share the same heap allocation. 
    /// If the string has already been interned, the existing handle is returned; otherwise, a new heap object is allocated for the string and its handle is returned. 
    /// This method ensures that memory usage is optimized by avoiding duplicate allocations for identical strings.
    /// </summary>
    /// <param name="text">The string to intern.</param>
    /// <returns>A handle representing the interned string in the heap.</returns>
    public HeapHandle InternString(string text)
    {
        if (TryGetInternedString(text, out var handle))
        {
            return handle;
        }

        handle = Allocate(new HeapStringObject(text));
        _internedStrings[text] = handle;

        return handle;
    }

    public string GetStringValue(HeapHandle handle) => Get<HeapStringObject>(handle).Value;

    /// <summary>
    /// Returns the tuple with these items, creating it only if no equal tuple is alive. Because every item is itself
    /// a number, boolean, interned string, interned tuple or reference, comparing items as <see cref="Value"/>s is
    /// comparing them by content, and equal tuples end up with the same handle.
    /// </summary>
    /// <param name="items">The items; the array is kept by the new tuple and must not be changed afterwards.</param>
    public HeapHandle InternTuple(Value[] items)
    {
        if (_internedTuples.TryGetValue(items, out var handle)
            && _slots[handle.HandleId] is HeapTupleObject existing
            && TupleItemsComparer.Instance.Equals(existing.Items, items))
        {
            return handle;
        }

        handle = Allocate(new HeapTupleObject(items));
        _internedTuples[items] = handle;

        return handle;
    }

    /// <summary>
    /// Returns true and the text when <paramref name="value"/> refers to a heap string.
    /// </summary>
    public bool TryGetString(Value value, out string text)
    {
        text = string.Empty;
        if (!value.IsHeapAllocated() || Get(value.GetRequiredHeapHandle()) is not HeapStringObject stringObject)
            return false;

        text = stringObject.Value;
        return true;
    }

    /// <summary>
    /// Attempts to retrieve the handle for the specified interned string. 
    /// If the string is found and its corresponding heap object is still valid, the method returns true and outputs the handle; 
    /// otherwise, it returns false and outputs a default handle. 
    /// </summary>
    /// <param name="text">The string to look up in the interned strings table.</param>
    /// <param name="handle">When this method returns, contains the handle associated with the interned string if found; otherwise, the default handle.</param>
    /// <returns>true if the interned string is found and valid; otherwise, false.</returns>
    public bool TryGetInternedString(string text, out HeapHandle handle)
    {
        if (_internedStrings.TryGetValue(text, out handle))
        {
            var slotObject = _slots[handle.HandleId];
            if (slotObject is HeapStringObject stringObject && stringObject.Value == text)
            {
                return true;
            }

            _internedStrings.Remove(text);
        }

        handle = default;
        return false;
    }

    /// <summary>
    /// Attempts to ensure that the specified number of free slots are available by performing garbage collection if
    /// necessary.  
    /// </summary>
    /// <remarks>If the required number of free slots cannot be made available after garbage collection, an
    /// out-of-memory error is thrown.</remarks>
    /// <param name="roots">A collection of root values that are used to determine which objects are reachable during garbage collection.</param>
    /// <param name="requestSlots">The minimum number of free slots required after garbage collection. Must be greater than zero. The default is 1.</param>
    public void MaybeCollect(IEnumerable<Value> roots, int requestSlots = 1)
    {
        if (_freeSlots.Count >= requestSlots)
        {
            return;
        }

        CollectGarbage(roots);

        while (_freeSlots.Count < requestSlots)
        {
            if (!TryGrow())
                throw HeapError.OutOfMemory();
        }

        // If the collection freed only a few slots, the next one would follow after a few allocations
        // and cost a full mark and sweep each time. Grow instead, so collections stay proportional to allocation.
        while (_freeSlots.Count < _slots.Length / MinFreeFractionAfterCollection && TryGrow())
        {
        }
    }

    /// <summary>
    /// True when the next allocation of <paramref name="requestSlots"/> slots needs a collection first.
    /// Lets callers skip building the root set when no collection will happen.
    /// </summary>
    public bool NeedsCollection(int requestSlots = 1) => _freeSlots.Count < requestSlots;

    /// <summary>
    /// Performs a garbage collection cycle using the specified root values as entry points.
    /// </summary>
    /// <remarks>Use this method to manually trigger garbage collection when managing memory for custom value
    /// objects. Only objects reachable from the provided roots will be preserved; all others are eligible for
    /// collection.</remarks>
    /// <param name="roots">A collection of root values from which object reachability is determined. Cannot be null.</param>
    public void CollectGarbage(IEnumerable<Value> roots)
    {
        MarkRoots(roots);
        Sweep();
    }

    public int FreeCount => _freeSlots.Count;

    /// <summary>
    /// Formats a value for printing, following references into arrays, maps and structs.
    /// </summary>
    public string FormatValue(Value value) => FormatValue(value, depth: 0);

    /// <summary>
    /// Formats a value the way <c>print</c> shows it: a string on its own prints as plain text (no quotes), while
    /// strings inside lists, maps, sets, tuples and structs keep their quotes so <c>["a b", "c"]</c> stays readable.
    /// </summary>
    public string FormatForDisplay(Value value)
        => TryGetString(value, out var text) ? text : FormatValue(value, depth: 0);

    private string FormatValue(Value value, int depth)
    {
        if (!value.IsHeapAllocated())
            return value.PrintValue();

        var obj = Get(value.GetRequiredHeapHandle());
        if (depth > 32)
            return "...";

        return obj switch
        {
            HeapArrayObject array => "[" + string.Join(", ", array.Elements.Select(v => FormatValue(v, depth + 1))) + "]",
            HeapMapObject map => "{" + string.Join(", ", map.Entries.Select(e => $"{FormatValue(e.Key, depth + 1)}: {FormatValue(e.Value, depth + 1)}")) + "}",
            HeapStructObject structObject => "{" + string.Join(", ", structObject.FieldNames.Select((name, i) => $"{name}: {FormatValue(structObject.Values[i], depth + 1)}")) + "}",
            HeapTupleObject tuple => "(" + string.Join(", ", tuple.Items.Select(v => FormatValue(v, depth + 1))) + ")",
            HeapSetObject set => "{" + string.Join(", ", set.Items.Select(v => FormatValue(v, depth + 1))) + "}",
            HeapCellObject cell => FormatValue(cell.Value, depth + 1),
            _ => obj.PrintValue(),
        };
    }

    void MarkRoots(IEnumerable<Value> roots)
    {
        foreach (var root in roots)
        {
            MarkValue(root);
        }

        // Trace with an explicit work list instead of recursion, so deeply nested data cannot overflow the
        // .NET stack, and reuse one cached delegate instead of allocating one per visited object.
        while (_markStack.TryPop(out var obj))
        {
            obj.VisitReferences(_markValue);
        }
    }

    void MarkValue(Value value)
    {
        if (!value.IsHeapAllocated())
            return;

        var obj = Get(value.GetRequiredHeapHandle());
        if (obj.IsMarked)
            return;

        obj.IsMarked = true;
        _markStack.Push(obj);
    }

    void Sweep()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            var obj = _slots[i];
            if (obj is null) continue;

            if (obj.IsMarked)
            {
                obj.IsMarked = false;
                continue;
            }

            _slots[i] = null!;
            _freeSlots.Push(i);
        }

        RemoveDeadInternedStrings();
        RemoveDeadInternedTuples();
    }

    void RemoveDeadInternedTuples()
    {
        if (_internedTuples.Count == 0)
            return;

        List<Value[]>? staleKeys = null;

        foreach (var entry in _internedTuples)
        {
            // The key array is the tuple's own Items array, so a live tuple is recognised by reference.
            if (_slots[entry.Value.HandleId] is not HeapTupleObject tuple || !ReferenceEquals(tuple.Items, entry.Key))
            {
                staleKeys ??= [];
                staleKeys.Add(entry.Key);
            }
        }

        if (staleKeys is null)
            return;

        foreach (var key in staleKeys)
        {
            _internedTuples.Remove(key);
        }
    }

    /// <summary>Compares tuple item arrays item by item, as <see cref="Value"/>s.</summary>
    private sealed class TupleItemsComparer : IEqualityComparer<Value[]>
    {
        public static readonly TupleItemsComparer Instance = new();

        public bool Equals(Value[]? x, Value[]? y)
            => ReferenceEquals(x, y) || (x is not null && y is not null && x.AsSpan().SequenceEqual(y));

        public int GetHashCode(Value[] items)
        {
            var hash = new HashCode();
            foreach (var item in items)
            {
                hash.Add(item);
            }

            return hash.ToHashCode();
        }
    }

    void RemoveDeadInternedStrings()
    {
        if (_internedStrings.Count == 0)
        {
            return;
        }

        List<string>? staleKeys = null;

        foreach (var entry in _internedStrings)
        {
            var slotObject = _slots[entry.Value.HandleId];
            if (slotObject is not HeapStringObject stringObject || stringObject.Value != entry.Key)
            {
                staleKeys ??= [];
                staleKeys.Add(entry.Key);
            }
        }

        if (staleKeys is null)
        {
            return;
        }

        foreach (var key in staleKeys)
        {
            _internedStrings.Remove(key);
        }
    }
}