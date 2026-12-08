using VmHeap = Lumi.VM.Heap.HeapManager;

namespace Lumi.VM.Heap.Tests;

[TestClass]
public sealed class HeapTests
{
    [TestMethod]
    public void InternString_SameText_ReturnsSameHandle()
    {
        var heap = new VmHeap();

        var first = heap.InternString("hello");
        var second = heap.InternString("hello");

        Assert.AreEqual(first, second);
    }

    [TestMethod]
    public void GetStringValue_InternedHandle_ReturnsStoredText()
    {
        var heap = new VmHeap();
        var handle = heap.InternString("hello");

        var value = heap.GetStringValue(handle);

        Assert.AreEqual("hello", value);
    }

    [TestMethod]
    public void Allocate_ArrayObject_RoundTrips()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapArrayObject([Value.FromNumber(1), Value.FromNumber(2)]));

        var array = heap.Get<HeapArrayObject>(handle);

        Assert.AreEqual(ValueKind.Array, array.Kind);
        Assert.HasCount(2, array.Elements);
        Assert.AreEqual(1d, array.Elements[0].Number);
        Assert.AreEqual(2d, array.Elements[1].Number);
    }

    [TestMethod]
    public void Allocate_StructObject_RoundTrips()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapStructObject("Point", new Dictionary<string, Value>(StringComparer.Ordinal)
        {
            ["x"] = Value.FromNumber(1),
            ["y"] = Value.FromNumber(2)
        }));

        var obj = heap.Get<HeapStructObject>(handle);

        Assert.AreEqual(ValueKind.Struct, obj.Kind);
        Assert.AreEqual("Point", obj.StructName);
        Assert.AreEqual(1d, obj.Fields["x"].Number);
        Assert.AreEqual(2d, obj.Fields["y"].Number);
    }

    [TestMethod]
    public void Allocate_NativeObject_RoundTrips()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapNativeObject("File", new Dictionary<string, Value>(StringComparer.Ordinal)));

        var obj = heap.Get<HeapNativeObject>(handle);

        Assert.AreEqual(ValueKind.NativeObject, obj.Kind);
        Assert.AreEqual("File", obj.NativeObjectName);
        Assert.HasCount(0, obj.Fields);
    }

    [TestMethod]
    public void Allocate_EnvironmentObject_RoundTrips()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapEnvironmentObject([Value.FromNumber(1), Value.FromBoolean(true)]));

        var environment = heap.Get<HeapEnvironmentObject>(handle);

        Assert.AreEqual(ValueKind.HeapObject, environment.Kind);
        Assert.HasCount(2, environment.Captures);
        Assert.AreEqual(1d, environment.Captures[0].Number);
        Assert.IsTrue(environment.Captures[1].Bool);
    }

    [TestMethod]
    public void Allocate_ClosureObject_RoundTrips()
    {
        var heap = new VmHeap();
        var environmentHandle = heap.Allocate(new HeapEnvironmentObject([Value.FromNumber(42)]));
        var closureHandle = heap.Allocate(new HeapClosureObject(123, Value.FromHeapObject(environmentHandle)));

        var closure = heap.Get<HeapClosureObject>(closureHandle);

        Assert.AreEqual(ValueKind.Function, closure.Kind);
        Assert.AreEqual(123, closure.FunctionAddress);
        Assert.AreEqual(environmentHandle, closure.Environment.GetRequiredHeapHandle());
    }

    [TestMethod]
    public void FormatValue_HeapArrayValue_PrintsArrayContents()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapArrayObject([Value.FromNumber(1), Value.FromNumber(2)]));

        var text = heap.FormatValue(Value.FromHeapObject(handle));

        Assert.AreEqual("[1, 2]", text);
    }

    [TestMethod]
    public void FormatValue_EnvironmentValue_PrintsCaptureList()
    {
        var heap = new VmHeap();
        var handle = heap.Allocate(new HeapEnvironmentObject([Value.FromNumber(1), Value.FromBoolean(true)]));

        var text = heap.FormatValue(Value.FromHeapObject(handle));

        Assert.AreEqual("[1, True]", text);
    }

    [TestMethod]
    public void FormatValue_ClosureValue_PrintsClosureMetadata()
    {
        var heap = new VmHeap();
        var environmentHandle = heap.Allocate(new HeapEnvironmentObject([]));
        var closureHandle = heap.Allocate(new HeapClosureObject(7, Value.FromHeapObject(environmentHandle)));

        var text = heap.FormatValue(Value.FromHeapObject(closureHandle));

        Assert.AreEqual("<closure@7>", text);
    }

    [TestMethod]
    public void CollectGarbage_UnrootedInternedString_RemovesInternEntry()
    {
        var heap = new VmHeap();
        heap.InternString("hello");

        heap.CollectGarbage([]);

        var found = heap.TryGetInternedString("hello", out _);
        Assert.IsFalse(found);
    }

    [TestMethod]
    public void CollectGarbage_ArrayRoot_PreservesReferencedString()
    {
        var heap = new VmHeap();
        var stringHandle = heap.InternString("hello");
        var arrayHandle = heap.Allocate(new HeapArrayObject([Value.FromHeapObject(stringHandle)]));

        heap.CollectGarbage([Value.FromHeapObject(arrayHandle)]);

        Assert.AreEqual("hello", heap.GetStringValue(stringHandle));
        Assert.IsTrue(heap.TryGetInternedString("hello", out var internedHandle));
        Assert.AreEqual(stringHandle, internedHandle);
    }

    [TestMethod]
    public void CollectGarbage_EnvironmentRoot_PreservesCapturedString()
    {
        var heap = new VmHeap();
        var stringHandle = heap.InternString("hello");
        var environmentHandle = heap.Allocate(new HeapEnvironmentObject([Value.FromHeapObject(stringHandle)]));

        heap.CollectGarbage([Value.FromHeapObject(environmentHandle)]);

        var environment = heap.Get<HeapEnvironmentObject>(environmentHandle);
        Assert.AreEqual(stringHandle, environment.Captures[0].GetRequiredHeapHandle());
        Assert.AreEqual("hello", heap.GetStringValue(stringHandle));
    }

    [TestMethod]
    public void CollectGarbage_ClosureRoot_PreservesEnvironmentAndCapturedString()
    {
        var heap = new VmHeap();
        var stringHandle = heap.InternString("hello");
        var environmentHandle = heap.Allocate(new HeapEnvironmentObject([Value.FromHeapObject(stringHandle)]));
        var closureHandle = heap.Allocate(new HeapClosureObject(9, Value.FromHeapObject(environmentHandle)));

        heap.CollectGarbage([Value.FromHeapObject(closureHandle)]);

        var environment = heap.Get<HeapEnvironmentObject>(environmentHandle);
        var closure = heap.Get<HeapClosureObject>(closureHandle);
        Assert.AreEqual(environmentHandle, closure.Environment.GetRequiredHeapHandle());
        Assert.AreEqual(stringHandle, environment.Captures[0].GetRequiredHeapHandle());
        Assert.AreEqual("hello", heap.GetStringValue(stringHandle));
    }

    [TestMethod]
    public void CollectGarbage_EnvironmentRoot_PreservesCapturedCellAndString()
    {
        var heap = new VmHeap();
        var stringHandle = heap.InternString("hello");
        var cellHandle = heap.Allocate(new HeapCellObject(Value.FromHeapObject(stringHandle)));
        var environmentHandle = heap.Allocate(new HeapEnvironmentObject([Value.FromHeapObject(cellHandle)]));

        heap.CollectGarbage([Value.FromHeapObject(environmentHandle)]);

        var cell = heap.Get<HeapCellObject>(cellHandle);
        Assert.AreEqual(stringHandle, cell.Value.GetRequiredHeapHandle());
        Assert.AreEqual("hello", heap.GetStringValue(stringHandle));
    }

    [TestMethod]
    public void CollectGarbage_StructRoot_PreservesReferencedArray()
    {
        var heap = new VmHeap();
        var arrayHandle = heap.Allocate(new HeapArrayObject([Value.FromNumber(42)]));
        var structHandle = heap.Allocate(new HeapStructObject("Container", new Dictionary<string, Value>(StringComparer.Ordinal)
        {
            ["items"] = Value.FromHeapObject(arrayHandle)
        }));

        heap.CollectGarbage([Value.FromHeapObject(structHandle)]);

        var array = heap.Get<HeapArrayObject>(arrayHandle);
        Assert.AreEqual(42d, array.Elements[0].Number);
    }

    [TestMethod]
    public void CollectGarbage_NativeObjectRoot_PreservesReferencedString()
    {
        var heap = new VmHeap();
        var stringHandle = heap.InternString("payload");
        var nativeHandle = heap.Allocate(new HeapNativeObject("File", new Dictionary<string, Value>(StringComparer.Ordinal)
        {
            ["lastRead"] = Value.FromHeapObject(stringHandle)
        }));

        heap.CollectGarbage([Value.FromHeapObject(nativeHandle)]);

        var nativeObject = heap.Get<HeapNativeObject>(nativeHandle);
        Assert.AreEqual(stringHandle, nativeObject.Fields["lastRead"].GetRequiredHeapHandle());
        Assert.AreEqual("payload", heap.GetStringValue(stringHandle));
    }

    [TestMethod]
    public void MaybeCollect_UnrootedObject_ReclaimsSlotForNextAllocation()
    {
        var heap = new VmHeap(capacity: 1);
        heap.Allocate(new HeapArrayObject([Value.FromNumber(1)]));

        heap.MaybeCollect([], requestSlots: 1);
        var handle = heap.Allocate(new HeapNativeObject("File", new Dictionary<string, Value>(StringComparer.Ordinal)));

        var obj = heap.Get<HeapNativeObject>(handle);
        Assert.AreEqual("File", obj.NativeObjectName);
    }

    [TestMethod]
    public void MaybeCollect_RootedObject_ThrowsWhenNoSlotsCanBeFreed()
    {
        var heap = new VmHeap(capacity: 1, maxCapacity: 1);
        var handle = heap.InternString("hello");

        var exception = Assert.ThrowsExactly<HeapError>(() => heap.MaybeCollect([Value.FromHeapObject(handle)], requestSlots: 1));

        Assert.AreEqual("Heap out of memory: no free slots available for allocation.", exception.Message);
    }

    [TestMethod]
    public void MaybeCollect_RootedObject_GrowsWhenBelowMaxCapacity()
    {
        var heap = new VmHeap(capacity: 1, maxCapacity: 4);
        var handle = heap.InternString("hello");

        heap.MaybeCollect([Value.FromHeapObject(handle)], requestSlots: 1);

        Assert.AreEqual(2, heap.Capacity);
        Assert.AreEqual("hello", heap.GetStringValue(handle));
    }

    [TestMethod]
    public void MaybeCollect_FewSlotsFreed_GrowsSoCollectionsDoNotRepeatEveryAllocation()
    {
        var heap = new VmHeap(capacity: 8, maxCapacity: 64);
        var roots = new List<Value>();
        for (var i = 0; i < 7; i++)
            roots.Add(Value.FromHeapObject(heap.Allocate(new HeapArrayObject([Value.FromNumber(i)]))));
        heap.Allocate(new HeapArrayObject([])); // garbage: the only slot a collection can free

        heap.MaybeCollect(roots, requestSlots: 1);

        Assert.AreEqual(16, heap.Capacity);
        Assert.IsGreaterThanOrEqualTo(16 / 4, heap.FreeCount);
    }

    [TestMethod]
    public void MaybeCollect_EnoughSlotsFreed_DoesNotGrow()
    {
        var heap = new VmHeap(capacity: 8, maxCapacity: 64);
        var root = Value.FromHeapObject(heap.Allocate(new HeapArrayObject([])));
        for (var i = 0; i < 7; i++)
            heap.Allocate(new HeapArrayObject([]));

        heap.MaybeCollect([root], requestSlots: 1);

        Assert.AreEqual(8, heap.Capacity);
        Assert.AreEqual(7, heap.FreeCount);
    }

    [TestMethod]
    public void CollectGarbage_DeeplyNestedArrays_MarksWithoutStackOverflow()
    {
        const int depth = 200_000;
        var heap = new VmHeap(capacity: depth + 1, maxCapacity: depth + 1);

        var inner = Value.FromHeapObject(heap.InternString("leaf"));
        for (var i = 0; i < depth; i++)
            inner = Value.FromHeapObject(heap.Allocate(new HeapArrayObject([inner])));

        heap.CollectGarbage([inner]);

        Assert.AreEqual(0, heap.FreeCount);
    }

    [TestMethod]
    public void NeedsCollection_ReflectsFreeSlots()
    {
        var heap = new VmHeap(capacity: 1);
        Assert.IsFalse(heap.NeedsCollection());

        heap.Allocate(new HeapArrayObject([]));
        Assert.IsTrue(heap.NeedsCollection());
    }

    [TestMethod]
    public void Allocate_WhenFull_GrowsUpToMaxCapacity()
    {
        var heap = new VmHeap(capacity: 2, maxCapacity: 8);

        for (var i = 0; i < 8; i++)
            heap.Allocate(new HeapArrayObject([Value.FromNumber(i)]));

        Assert.AreEqual(8, heap.Capacity);
        Assert.ThrowsExactly<HeapError>(() => heap.Allocate(new HeapArrayObject([])));
    }
}
