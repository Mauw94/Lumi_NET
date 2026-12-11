using Lumi.StdLib;
using Lumi.VM.Heap;

namespace Lumi.VM;

/// <summary>
/// Provides functionality to dispatch method calls on native members, such as arrays and prelude objects.
/// </summary>
internal static class NativeMemberDispatcher
{
    public static Value Invoke(HeapManager heap, Value receiverValue, string methodName, IReadOnlyList<Value> args)
        => Invoke(heap, receiverValue, heap.Get<HeapObject>(receiverValue.GetRequiredHeapHandle()), methodName, args, validated: false);

    /// <summary>
    /// Invokes <paramref name="methodName"/> on an already-resolved receiver object.
    /// </summary>
    /// <param name="validated">
    /// True when this call site already passed the method-name and argument-count check for this kind of receiver,
    /// so the standard library registry lookup can be skipped.
    /// </param>
    public static Value Invoke(HeapManager heap, Value receiverValue, HeapObject target, string methodName, IReadOnlyList<Value> args, bool validated, IReadOnlyList<string>? scriptArguments = null)
    {
        return target.Kind switch
        {
            ValueKind.Array => InvokeArrayMethod(heap, (HeapArrayObject)target, receiverValue, methodName, args, validated),
            ValueKind.String => InvokeStringMethod(heap, (HeapStringObject)target, methodName, args, validated),
            ValueKind.Map => InvokeMapMethod(heap, (HeapMapObject)target, receiverValue, methodName, args, validated),
            ValueKind.Set => InvokeSetMethod(heap, (HeapSetObject)target, receiverValue, methodName, args, validated),
            ValueKind.Tuple => InvokeTupleMethod((HeapTupleObject)target, methodName, args, validated),
            ValueKind.NativeObject => InvokePreludeMethod(heap, (HeapNativeObject)target, methodName, args, validated, scriptArguments),
            _ => throw VirtualMachineError.MethodTargetNotSupported(methodName, target.Kind)
        };
    }

    private static Value InvokeArrayMethod(HeapManager heap, HeapArrayObject target, Value receiverValue, string methodName, IReadOnlyList<Value> args, bool validated)
    {
        if (target.Elements is null)
            throw VirtualMachineError.ListMethodTargetNotArray(target.Kind);

        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetArrayMethod(methodName, out var descriptor))
                throw VirtualMachineError.UnknownListMethod(methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        var elements = target.Elements;

        return methodName switch
        {
            StdLibConstants.ArrayMethods.Add => AddArrayItem(target, args[0], receiverValue),
            StdLibConstants.ArrayMethods.Remove => RemoveArrayItem(target, args[0]),
            StdLibConstants.ArrayMethods.RemoveAt => RemoveArrayItemAt(target, args[0]),
            StdLibConstants.ArrayMethods.Length => Value.FromNumber(elements.Count),
            StdLibConstants.ArrayMethods.Contains => Value.FromBoolean(elements.Contains(args[0])),
            StdLibConstants.ArrayMethods.IndexOf => Value.FromNumber(elements.IndexOf(args[0])),
            StdLibConstants.ArrayMethods.Sort => SortArray(heap, target, receiverValue),
            StdLibConstants.ArrayMethods.Reverse => ReverseArray(target, receiverValue),
            StdLibConstants.ArrayMethods.Join => JoinArray(heap, target, args[0]),
            StdLibConstants.ArrayMethods.Sum => Value.FromNumber(elements.Sum(static v => v.Number)),
            StdLibConstants.ArrayMethods.Min => ArrayExtreme(heap, target, methodName, pickLarger: false),
            StdLibConstants.ArrayMethods.Max => ArrayExtreme(heap, target, methodName, pickLarger: true),
            _ => throw VirtualMachineError.UnknownListMethod(methodName)
        };
    }

    private static Value RemoveArrayItemAt(HeapArrayObject target, Value indexValue)
    {
        var index = ToIndex(indexValue);
        if (index < 0 || index >= target.Elements.Count)
            throw VirtualMachineError.IndexOutOfRange(index, target.Elements.Count);

        var removed = target.Elements[index];
        target.Elements.RemoveAt(index);

        return removed;
    }

    private static Value SortArray(HeapManager heap, HeapArrayObject target, Value receiverValue)
    {
        var comparer = Comparer<Value>.Create((a, b) => CompareValues(heap, a, b));
        // List.Sort is unstable; sort a copy with OrderBy so equal elements keep their order.
        var sorted = target.Elements.OrderBy(static v => v, comparer).ToList();
        target.Elements.Clear();
        target.Elements.AddRange(sorted);

        return receiverValue;
    }

    private static Value ReverseArray(HeapArrayObject target, Value receiverValue)
    {
        target.Elements.Reverse();

        return receiverValue;
    }

    private static Value JoinArray(HeapManager heap, HeapArrayObject target, Value separatorValue)
    {
        var separator = GetRequiredStringArgument(StdLibConstants.ArrayMethods.Join, 0, separatorValue, heap);
        var parts = target.Elements.Select(v => heap.TryGetString(v, out var text) ? text : heap.FormatValue(v));

        return NewString(heap, string.Join(separator, parts));
    }

    private static Value ArrayExtreme(HeapManager heap, HeapArrayObject target, string methodName, bool pickLarger)
    {
        if (target.Elements.Count == 0)
            throw VirtualMachineError.InvalidFunctionCall($"Cannot take '{methodName}' of an empty list.");

        var best = target.Elements[0];
        for (var i = 1; i < target.Elements.Count; i++)
        {
            var comparison = CompareValues(heap, target.Elements[i], best);
            if (pickLarger ? comparison > 0 : comparison < 0)
                best = target.Elements[i];
        }

        return best;
    }

    /// <summary>
    /// Orders values for sorting: numbers numerically, strings ordinally, booleans false before true.
    /// Mixed kinds are ordered by kind so sorting never throws.
    /// </summary>
    internal static int CompareValues(HeapManager heap, Value a, Value b)
    {
        var aIsString = heap.TryGetString(a, out var aText);
        var bIsString = heap.TryGetString(b, out var bText);

        if (aIsString && bIsString)
            return string.CompareOrdinal(aText, bText);

        if (a.Kind == ValueKind.Number && b.Kind == ValueKind.Number)
            return a.Number.CompareTo(b.Number);

        if (a.Kind == ValueKind.Boolean && b.Kind == ValueKind.Boolean)
            return a.Bool.CompareTo(b.Bool);

        // Tuples sort item by item, so a list of (row, col) points sorts by row, then column.
        if (a.IsHeapAllocated() && b.IsHeapAllocated()
            && heap.Get<HeapObject>(a.GetRequiredHeapHandle()) is HeapTupleObject aTuple
            && heap.Get<HeapObject>(b.GetRequiredHeapHandle()) is HeapTupleObject bTuple)
        {
            var count = Math.Min(aTuple.Items.Length, bTuple.Items.Length);
            for (var i = 0; i < count; i++)
            {
                var comparison = CompareValues(heap, aTuple.Items[i], bTuple.Items[i]);
                if (comparison != 0)
                    return comparison;
            }

            return aTuple.Items.Length.CompareTo(bTuple.Items.Length);
        }

        return a.Kind.CompareTo(b.Kind);
    }

    private static Value InvokeStringMethod(HeapManager heap, HeapStringObject target, string methodName, IReadOnlyList<Value> args, bool validated)
    {
        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetStringMethod(methodName, out var descriptor))
                throw VirtualMachineError.UnknownStringMethod(methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        var text = target.Value;

        return methodName switch
        {
            StdLibConstants.StringMethods.Length => Value.FromNumber(text.Length),
            StdLibConstants.StringMethods.ToInt => ParseNumber(text),
            StdLibConstants.StringMethods.Trim => NewString(heap, text.Trim()),
            StdLibConstants.StringMethods.Split => SplitString(heap, text, GetRequiredStringArgument(methodName, 0, args[0], heap)),
            StdLibConstants.StringMethods.Chars => NewArray(heap, text.Select(c => NewString(heap, c.ToString()))),
            StdLibConstants.StringMethods.IndexOf => Value.FromNumber(text.IndexOf(GetRequiredStringArgument(methodName, 0, args[0], heap), StringComparison.Ordinal)),
            StdLibConstants.StringMethods.Contains => Value.FromBoolean(text.Contains(GetRequiredStringArgument(methodName, 0, args[0], heap), StringComparison.Ordinal)),
            StdLibConstants.StringMethods.Substring => Substring(heap, text, args),
            StdLibConstants.StringMethods.StartsWith => Value.FromBoolean(text.StartsWith(GetRequiredStringArgument(methodName, 0, args[0], heap), StringComparison.Ordinal)),
            StdLibConstants.StringMethods.EndsWith => Value.FromBoolean(text.EndsWith(GetRequiredStringArgument(methodName, 0, args[0], heap), StringComparison.Ordinal)),
            StdLibConstants.StringMethods.Replace => NewString(heap, text.Replace(
                GetRequiredStringArgument(methodName, 0, args[0], heap),
                GetRequiredStringArgument(methodName, 1, args[1], heap),
                StringComparison.Ordinal)),
            _ => throw VirtualMachineError.UnknownStringMethod(methodName)
        };
    }

    private static Value ParseNumber(string text)
    {
        if (double.TryParse(text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return Value.FromNumber(number);

        throw VirtualMachineError.InvalidNumberFormat(text);
    }

    /// <summary>
    /// Splits a string on a separator. An empty separator splits on runs of whitespace and drops empty entries,
    /// which is what most puzzle inputs like "1   2  3" need.
    /// </summary>
    private static Value SplitString(HeapManager heap, string text, string separator)
    {
        var parts = separator.Length == 0
            ? text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            : text.Split(separator, StringSplitOptions.None);

        return NewArray(heap, parts.Select(part => NewString(heap, part)));
    }

    private static Value Substring(HeapManager heap, string text, IReadOnlyList<Value> args)
    {
        var start = ToIndex(args[0]);
        var end = ToIndex(args[1]);

        if (start < 0 || end > text.Length || start > end)
            throw VirtualMachineError.InvalidFunctionCall($"substring({start}, {end}) is out of range for a string of length {text.Length}.");

        return NewString(heap, text[start..end]);
    }

    private static Value InvokeMapMethod(HeapManager heap, HeapMapObject target, Value receiverValue, string methodName, IReadOnlyList<Value> args, bool validated)
    {
        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetMapMethod(methodName, out var descriptor))
                throw VirtualMachineError.UnknownMapMethod(methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        switch (methodName)
        {
            case StdLibConstants.MapMethods.Get:
                return target.TryGet(args[0], out var value) ? value : Value.Undefined();
            case StdLibConstants.MapMethods.GetOr:
                return target.TryGet(args[0], out var existing) ? existing : args[1];
            case StdLibConstants.MapMethods.Set:
                target.Set(args[0], args[1]);
                return receiverValue;
            case StdLibConstants.MapMethods.Has:
                return Value.FromBoolean(target.ContainsKey(args[0]));
            case StdLibConstants.MapMethods.Remove:
                return Value.FromBoolean(target.Remove(args[0]));
            case StdLibConstants.MapMethods.Keys:
                return NewArray(heap, target.Keys);
            case StdLibConstants.MapMethods.Values:
                return NewArray(heap, target.Values);
            case StdLibConstants.MapMethods.Length:
                return Value.FromNumber(target.Count);
            default:
                throw VirtualMachineError.UnknownMapMethod(methodName);
        }
    }

    private static Value InvokeSetMethod(HeapManager heap, HeapSetObject target, Value receiverValue, string methodName, IReadOnlyList<Value> args, bool validated)
    {
        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetSetMethod(methodName, out var descriptor))
                throw VirtualMachineError.UnknownSetMethod(methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        switch (methodName)
        {
            case StdLibConstants.SetMethods.Add:
                target.Add(args[0]);
                return receiverValue;
            case StdLibConstants.SetMethods.Has:
            case StdLibConstants.SetMethods.Contains:
                return Value.FromBoolean(target.Contains(args[0]));
            case StdLibConstants.SetMethods.Remove:
                return Value.FromBoolean(target.Remove(args[0]));
            case StdLibConstants.SetMethods.Length:
                return Value.FromNumber(target.Count);
            case StdLibConstants.SetMethods.Values:
                return NewArray(heap, target.Items);
            default:
                throw VirtualMachineError.UnknownSetMethod(methodName);
        }
    }

    private static Value InvokeTupleMethod(HeapTupleObject target, string methodName, IReadOnlyList<Value> args, bool validated)
    {
        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetTupleMethod(methodName, out var descriptor))
                throw VirtualMachineError.UnknownTupleMethod(methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        return methodName switch
        {
            StdLibConstants.TupleMethods.Length => Value.FromNumber(target.Items.Length),
            _ => throw VirtualMachineError.UnknownTupleMethod(methodName)
        };
    }

    /// <summary>
    /// <c>Set.create()</c> makes an empty set; <c>Set.from(items)</c> fills one from a list, string, tuple, map (its keys) or set.
    /// </summary>
    private static Value InvokeSetPreludeMethod(HeapManager heap, string methodName, IReadOnlyList<Value> args)
    {
        var set = new HeapSetObject();

        if (methodName == StdLibConstants.SetPreludeMethods.From)
        {
            var source = args[0];
            var sourceObject = source.IsHeapAllocated() ? heap.Get<HeapObject>(source.GetRequiredHeapHandle()) : null;
            IEnumerable<Value> items = sourceObject switch
            {
                HeapArrayObject array => array.Elements,
                HeapTupleObject tuple => tuple.Items,
                HeapSetObject other => other.Items,
                HeapMapObject map => map.Keys,
                HeapStringObject text => text.Value.Select(c => NewString(heap, c.ToString())).ToList(),
                _ => throw VirtualMachineError.MethodArgumentTypeMismatch(methodName, 0, ValueKind.Array, sourceObject?.Kind ?? source.Kind),
            };

            foreach (var item in items)
            {
                set.Add(item);
            }
        }
        else if (methodName != StdLibConstants.SetPreludeMethods.Create)
        {
            throw VirtualMachineError.UnknownPreludeMethod(StandardLibraryRegistry.SetPreludeName, methodName);
        }

        return Value.FromHeapObject(heap.Allocate(set));
    }

    /// <summary>The starting point for <c>Clock.now()</c>; only differences between two readings mean anything.</summary>
    private static readonly long ProcessStart = System.Diagnostics.Stopwatch.GetTimestamp();

    /// <summary>
    /// <c>Assert.equal(actual, expected)</c> and <c>Assert.isTrue(condition, message)</c> stop the program with an
    /// error when the check fails, and do nothing when it passes.
    /// </summary>
    private static Value InvokeAssertPreludeMethod(HeapManager heap, string methodName, IReadOnlyList<Value> args)
    {
        switch (methodName)
        {
            case StdLibConstants.AssertPreludeMethods.Equal:
                if (!AreEqual(heap, args[0], args[1]))
                    throw VirtualMachineError.AssertionFailed($"expected {heap.FormatValue(args[1])}, got {heap.FormatValue(args[0])}");
                return Value.Undefined();

            case StdLibConstants.AssertPreludeMethods.IsTrue:
                if (!args[0].Bool)
                {
                    var message = heap.TryGetString(args[1], out var text) ? text : heap.FormatValue(args[1]);
                    throw VirtualMachineError.AssertionFailed(message);
                }
                return Value.Undefined();

            default:
                throw VirtualMachineError.UnknownPreludeMethod(StandardLibraryRegistry.AssertPreludeName, methodName);
        }
    }

    /// <summary>The same comparison as <c>==</c>: by value for numbers, booleans, strings and tuples.</summary>
    private static bool AreEqual(HeapManager heap, Value a, Value b)
        => a.Equals(b)
            || (heap.TryGetString(a, out var aText) && heap.TryGetString(b, out var bText) && aText == bText);

    private static Value InvokeMathPreludeMethod(string methodName, IReadOnlyList<Value> args)
    {
        double Arg(int i)
        {
            if (args[i].Kind != ValueKind.Number)
                throw VirtualMachineError.MethodArgumentTypeMismatch(methodName, i, ValueKind.Number, args[i].Kind);

            return args[i].Number;
        }

        return methodName switch
        {
            StdLibConstants.MathPreludeMethods.Abs => Value.FromNumber(Math.Abs(Arg(0))),
            StdLibConstants.MathPreludeMethods.Min => Value.FromNumber(Math.Min(Arg(0), Arg(1))),
            StdLibConstants.MathPreludeMethods.Max => Value.FromNumber(Math.Max(Arg(0), Arg(1))),
            StdLibConstants.MathPreludeMethods.Floor => Value.FromNumber(Math.Floor(Arg(0))),
            StdLibConstants.MathPreludeMethods.Ceil => Value.FromNumber(Math.Ceiling(Arg(0))),
            StdLibConstants.MathPreludeMethods.Sqrt => Value.FromNumber(Math.Sqrt(Arg(0))),
            StdLibConstants.MathPreludeMethods.Pow => Value.FromNumber(Math.Pow(Arg(0), Arg(1))),
            _ => throw VirtualMachineError.UnknownPreludeMethod(StandardLibraryRegistry.MathPreludeName, methodName)
        };
    }

    private static int ToIndex(Value value)
    {
        if (value.Kind != ValueKind.Number)
            throw VirtualMachineError.InvalidIndexType(value.Kind);

        return (int)value.Number;
    }

    private static Value NewString(HeapManager heap, string text) => Value.FromHeapObject(heap.InternString(text));

    private static Value NewArray(HeapManager heap, IEnumerable<Value> values)
        => Value.FromHeapObject(heap.Allocate(new HeapArrayObject([.. values])));

    private static Value InvokePreludeMethod(HeapManager heap, HeapNativeObject target, string methodName, IReadOnlyList<Value> args, bool validated, IReadOnlyList<string>? scriptArguments)
    {
        var preludeName = target.NativeObjectName ?? throw VirtualMachineError.UnknownPreludeGlobal("<unknown>");

        if (!validated)
        {
            if (!StandardLibraryRegistry.TryGetPreludeMethod(preludeName, methodName, out var descriptor))
                throw VirtualMachineError.UnknownPreludeMethod(preludeName, methodName);

            ValidateArgumentCount(methodName, descriptor!.ParameterTypes.Count, args.Count);
        }

        return preludeName switch
        {
            StandardLibraryRegistry.FilePreludeName => InvokeFilePreludeMethod(heap, methodName, args),
            StandardLibraryRegistry.MapPreludeName => Value.FromHeapObject(heap.Allocate(new HeapMapObject())),
            StandardLibraryRegistry.MathPreludeName => InvokeMathPreludeMethod(methodName, args),
            StandardLibraryRegistry.SetPreludeName => InvokeSetPreludeMethod(heap, methodName, args),
            StandardLibraryRegistry.AssertPreludeName => InvokeAssertPreludeMethod(heap, methodName, args),
            StandardLibraryRegistry.ClockPreludeName => Value.FromNumber(System.Diagnostics.Stopwatch.GetElapsedTime(ProcessStart).TotalMilliseconds),
            StandardLibraryRegistry.ScriptPreludeName => NewArray(heap, (scriptArguments ?? []).Select(argument => NewString(heap, argument)).ToList()),
            _ => throw VirtualMachineError.UnknownPreludeGlobal(preludeName)
        };
    }

    private static Value InvokeFilePreludeMethod(HeapManager heap, string methodName, IReadOnlyList<Value> args)
    {
        try
        {
            return methodName switch
            {
                StdLibConstants.FilePreludeMethods.ReadText => ReadText(heap, args),
                StdLibConstants.FilePreludeMethods.WriteText => WriteText(heap, args),
                StdLibConstants.FilePreludeMethods.AppendText => AppendText(heap, args),
                StdLibConstants.FilePreludeMethods.ReadLines => ReadLines(heap, args),
                StdLibConstants.FilePreludeMethods.WriteLines => WriteLines(heap, args),
                StdLibConstants.FilePreludeMethods.Delete => Delete(heap, args),
                StdLibConstants.FilePreludeMethods.Create => Create(heap, args),
                _ => throw VirtualMachineError.UnknownPreludeMethod(StandardLibraryRegistry.FilePreludeName, methodName)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            throw VirtualMachineError.PreludeMethodIoFailure(StandardLibraryRegistry.FilePreludeName, methodName, ex);
        }
    }

    private static string ReadAllText(HeapManager heap, string methodName, IReadOnlyList<Value> args)
        => File.ReadAllText(GetRequiredStringArgument(methodName, 0, args[0], heap));

    private static Value ReadText(HeapManager heap, IReadOnlyList<Value> args)
        => Value.FromHeapObject(heap.InternString(ReadAllText(heap, StdLibConstants.FilePreludeMethods.ReadText, args)));

    private static Value Delete(HeapManager heap, IReadOnlyList<Value> args)
    {
        var path = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.Delete, 0, args[0], heap);
        File.Delete(path);

        return Value.Undefined();
    }

    private static Value Create(HeapManager heap, IReadOnlyList<Value> args)
    {
        var path = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.Create, 0, args[0], heap);
        using var fileStream = File.Create(path);

        return Value.Undefined();
    }

    private static Value AppendText(HeapManager heap, IReadOnlyList<Value> args)
    {
        var path = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.AppendText, 0, args[0], heap);
        var contents = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.AppendText, 1, args[1], heap);
        File.AppendAllText(path, contents);

        return Value.Undefined();
    }

    private static Value WriteLines(HeapManager heap, IReadOnlyList<Value> args)
    {
        var path = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.WriteLines, 0, args[0], heap);
        var linesArray = GetRequiredArrayArgument(StdLibConstants.FilePreludeMethods.WriteLines, 1, args[1], heap);

        var lines = new string[linesArray.Elements.Count];
        for (var i = 0; i < linesArray.Elements.Count; i++)
        {
            var element = linesArray.Elements[i];
            lines[i] = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.WriteLines, 1, element, heap);
        }

        File.WriteAllLines(path, lines);

        return Value.Undefined();
    }

    private static Value AddArrayItem(HeapArrayObject target, Value item, Value receiverValue)
    {
        target.Elements.Add(item);

        return receiverValue;
    }

    private static Value RemoveArrayItem(HeapArrayObject target, Value item)
    {
        var removed = target.Elements.Remove(item);

        return Value.FromBoolean(removed);
    }

    private static Value WriteText(HeapManager heap, IReadOnlyList<Value> args)
    {
        var path = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.WriteText, 0, args[0], heap);
        var contents = GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.WriteText, 1, args[1], heap);
        File.WriteAllText(path, contents);

        return Value.Undefined();
    }

    private static string GetRequiredStringArgument(string methodName, int parameterIndex, Value value, HeapManager? heap)
    {
        if (heap is not null && value.IsHeapAllocated())
        {
            return heap.GetStringValue(value.GetRequiredHeapHandle());
        }

        throw VirtualMachineError.MethodArgumentTypeMismatch(methodName, parameterIndex, ValueKind.String, value.Kind);
    }

    private static HeapArrayObject GetRequiredArrayArgument(string methodName, int parameterIndex, Value value, HeapManager heap)
    {
        if (!value.IsHeapAllocated())
            throw VirtualMachineError.MethodArgumentTypeMismatch(methodName, parameterIndex, ValueKind.Array, value.Kind);

        return heap.Get<HeapArrayObject>(value.GetRequiredHeapHandle());
    }

    private static void ValidateArgumentCount(string methodName, int expected, int actual)
    {
        if (expected != actual)
            throw VirtualMachineError.MethodArgumentCountMismatch(methodName, expected, actual);
    }

    private static Value ReadLines(HeapManager heap, IReadOnlyList<Value> args)
    {
        var lines = File.ReadAllLines(GetRequiredStringArgument(StdLibConstants.FilePreludeMethods.ReadLines, 0, args[0], heap));
        var values = new List<Value>(lines.Length);

        foreach (var line in lines)
        {
            var handle = heap.InternString(line);
            values.Add(Value.FromHeapObject(handle));
        }

        return Value.FromHeapObject(heap.Allocate(new HeapArrayObject(values)));
    }
}