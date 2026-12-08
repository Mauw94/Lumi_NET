# Performance analysis (optimization round 1)

This document records where Lumi spends its time today and what to change first. It is based on reading the
VM, heap and compiler code, and on measurements with the new `Lumi.Benchmarks` tool.

## Summary

- **The front end is not a concern.** Lexing, parsing, semantic analysis and code generation take well under
  0.1 ms per script, including the AoC solutions. Every cost below is in the VM and the heap.
- **The worst problem is the garbage collector when the heap is almost full of live objects.** The heap only
  grows when a collection frees *nothing*. When it frees only a handful of slots, the VM collects again after a
  handful of allocations. A loop that runs in 13–20 ms becomes 132–313 ms and allocates up to **2.1 GB** of
  .NET memory (benchmark rows "GC: … live").
- **Many hot instructions allocate .NET memory even when no collection runs.** Root enumerators, argument
  arrays, prelude objects and one-character strings are all allocated per instruction. AoC day 3 on a
  120×120 grid allocates **150 MB** in 118 ms, almost all of it garbage from `grid[r][c]` and the `"#"` constant.
- **The interpreter loop costs about 4–6 ns per instruction.** That is slow for a switch-based VM. `Value` is
  32 bytes, `Instruction` is 24 bytes with a nullable operand, and every variable read checks the heap for a
  closure cell.

The first three steps in the [recommended order](#recommended-order) are small, low-risk changes. They should
fix the pathological cases and most of the allocation.

## Status

All 16 findings are addressed. Results are in three sections:

- [After steps 1–3](#after-steps-13)
- [After findings 6, 10, 12 and 15](#after-findings-6-10-12-and-15)
- [After findings 7–9, 11, 13, 14 and 16](#after-findings-79-11-13-14-and-16)

The tables under "How it was measured" are the original baseline. Finding 13 is handled with documentation,
not a code change: building strings with `list.join("")` is now in `LANGUAGE_FEATURES.md`. What's left is in
[Next steps](#next-steps).

## How it was measured

```text
dotnet run -c Release --project Lumi.Benchmarks            # all workloads
dotnet run -c Release --project Lumi.Benchmarks -- GC      # only workloads whose name contains "GC"
```

Each workload is parsed, analysed, compiled and executed twice, and the second run is reported, so JIT time is
not counted. "vm alloc" is the managed memory allocated by `VirtualMachine.Execute`. "gen0" is the number of
.NET gen-0 collections during that run. Numbers are from one Windows machine on .NET 10, Release build,
8 December 2026. Compare them relative to each other, not as absolute targets.

| Workload | parse | analyze | codegen | VM ms | VM alloc | gen0 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| arith loop 1M | 0.02 | 0.03 | 0.03 | 68.2 | 0.0 MB | 0 |
| fib(25) calls | 0.02 | 0.01 | 0.04 | 23.3 | 0.0 MB | 0 |
| while + && 1M | 0.02 | 0.01 | 0.02 | 104.2 | 0.0 MB | 0 |
| list read 200k | 0.02 | 0.02 | 0.03 | 14.4 | 0.1 MB | 0 |
| list.length() 1M | 0.02 | 0.01 | 0.02 | 80.9 | 22.9 MB | 0 |
| string index 200k | 0.03 | 0.01 | 0.03 | 51.2 | 44.3 MB | 1 |
| string concat 20k | 0.03 | 0.02 | 0.04 | 110.8 | 388.2 MB | 10 |
| unique strings 50k | 0.03 | 0.02 | 0.03 | 25.5 | 39.0 MB | 1 |
| map count 200k | 0.03 | 0.02 | 0.03 | 74.3 | 17.1 MB | 0 |
| struct fields 300k | 0.03 | 0.03 | 0.04 | 68.0 | 0.0 MB | 0 |
| struct alloc 100k | 0.02 | 0.02 | 0.03 | 25.8 | 50.4 MB | 2 |
| closure calls 200k | 0.02 | 0.01 | 0.03 | 52.1 | 0.0 MB | 0 |
| Math prelude 300k | 0.02 | 0.01 | 0.02 | 57.7 | 75.6 MB | 2 |
| GC: 0 live, 100k allocs | 0.05 | 0.03 | 0.04 | 19.8 | 47.3 MB | 1 |
| GC: 1015 live, 100k allocs | 0.04 | 0.05 | 0.07 | **132.3** | **936.5 MB** | 20 |
| GC: 1500 live, 100k allocs | 0.02 | 0.04 | 0.06 | 13.3 | 65.1 MB | 1 |
| GC: 2040 live, 100k allocs | 0.05 | 0.04 | 0.05 | **312.8** | **2127.9 MB** | 44 |
| AoC day03 (120×120 grid) | 0.04 | 0.03 | 0.06 | 118.3 | 150.7 MB | 4 |
| AoC day01 (puzzle input) | 0.02 | 0.02 | 0.03 | 1.8 | 0.9 MB | 0 |

The "GC" rows run the same loop with a different number of objects kept alive. With 1015 or 2040 live objects,
the heap (1024 and then 2048 slots) is almost full, and the same work becomes 7–16× slower. With 1500 live
objects the heap has already grown to 2048 slots with room to spare, and the problem disappears.

Sizes of the core structs (`Unsafe.SizeOf`):

| Struct | Size |
| --- | ---: |
| `Value` | 32 bytes |
| `Instruction` | 24 bytes |
| `Constant` | 24 bytes |

## Findings

Each finding lists where the cost is, the evidence and a suggested fix. They are grouped by expected impact.

### High impact

#### 1. GC thrashes when the heap is nearly full

`HeapManager.MaybeCollect` collects only when there are no free slots. It grows the heap only if the
collection freed nothing (`Lumi.VM/Heap/HeapManager.cs`, `MaybeCollect`). If 1015 of 1024 slots hold live
objects, each collection frees about 9 slots, so the VM runs a full mark and sweep about every 9 allocations.
The cost is O(live objects) per few allocations, which is quadratic overall.

Two things make each collection worse:

- `MarkObject` calls `obj.VisitReferences(MarkValue)`. Converting the method group `MarkValue` allocates a new
  delegate for **every object marked**, which accounts for most of the 2.1 GB.
- Marking is recursive, so a long chain of nested lists or structs can overflow the .NET stack.

**Fix:**
- After a collection, grow the heap when less than about 25–50 % of it is free, not only when 0 % is free.
  This is the usual policy: it keeps collections proportional to allocation.
- Cache the mark delegate in a field, or better, mark with an explicit `Stack<HeapHandle>` work list. A work
  list removes both the delegate allocation and the recursion.

#### 2. Root enumeration allocates on every heap-touching instruction

Before every allocation and every interning, the VM calls `_heap.MaybeCollect(Roots([...]))` or
`MaybeCollect(EnumerateRoots())` (`Lumi.VM/VirtualMachine.cs`: `Add`, `PushConst`, `LoadIndex`,
`AllocateHeapValue`). `Roots` and `EnumerateRoots` are iterator methods, and `[a, b]` builds an array. That
means one or two enumerator objects plus an array are allocated **every time**, even though `MaybeCollect`
returns immediately unless the heap is full.

Every string constant push, string index, string concatenation and allocation pays this cost.

**Fix:** check before building roots: `if (_heap.FreeCount == 0) CollectGarbage(...)`. Better still, give the
heap a non-allocating way to walk the roots, such as a method that takes the VM's stack array, variable array
and up to two extra `Value`s, or a `ReadOnlySpan<Value>`.

#### 3. String constants are re-interned on every `PushConst`

`ConstantToValue` calls `_heap.InternString(constant.String)` each time a string literal is pushed. That
hashes the whole string and does a dictionary lookup, after the root-enumeration allocation from finding 2.
In day 3, `isTree` pushes `"#"` four times per inner iteration.

**Fix:** at the start of `Execute`, convert the constant pool once into a `Value[]`, with strings interned once,
and make `PushConst` a plain array read. Keep that array as a GC root so the interned constant strings are
never collected.

#### 4. Indexing a string allocates a new string every time

`LoadIndex` on a string runs `stringObject.Value[index].ToString()` and interns the result, after allocating
roots (finding 2). AoC grids are mostly `grid[r][c]`, so this is the hot path of day 3 and of most grid
puzzles. The "string index 200k" row allocates about 220 bytes per iteration.

**Fix:**
- Cache the heap handles of single-character strings, for example a rooted 128-entry array for ASCII, and
  return the cached handle.
- Longer term, consider a `Char` value kind, or a `charAt`/`code` method that returns a number, so comparisons
  like `== "#"` don't touch the heap at all.

#### 5. Every use of `Math`, `File` or `Map` allocates a heap object

`LoadPreludeGlobal` allocates a new `HeapNativeObject` with an empty `Dictionary` each time the name appears.
`Math.abs(x)` in a loop therefore allocates about 250 bytes, takes a heap slot and eventually triggers Lumi
GC cycles ("Math prelude 300k": 75.6 MB).

**Fix:** create one native object per prelude name per VM, cache its handle and root it. Prelude objects have
no state, so sharing them is safe.

#### 6. Native method calls allocate and dispatch by string

For lists, strings, maps and preludes, `CallMemberMethod` allocates `new Value[argumentCount]` even when the
argument count is 0. "list.length() 1M" allocates 22.9 MB just for empty arrays. `NativeMemberDispatcher`
then does:

1. a type switch,
2. a `StandardLibraryRegistry` dictionary lookup by method name,
3. a `switch` on the method-name string.

**Fix:**
- Use `Array.Empty<Value>()` for zero arguments, or pass a `ReadOnlySpan<Value>` slice of the operand stack.
- Resolve the method once, either at code generation (the analyzer already knows the receiver type in most
  cases) or with a per-call-site cache keyed by receiver kind. The resolved method can be a small integer id
  or a delegate.

### Medium impact: per-instruction overhead

These affect every program, including pure-number code. That code runs at about 4.4 ns per instruction in
"arith loop 1M" (17 instructions × 1M iterations in 68 ms) and about 5.5 ns per instruction in "while + && 1M".

#### 7. `Value` is 32 bytes

`Value` stores `Kind`, a `double`, a `bool` and a `HeapHandle?`, where the nullable handle adds its own flag.
Every push, pop, variable read and write, list element and map key copies 32 bytes. `Equals` compares four
fields, and `GetHashCode` combines four, which matters for map keys.

**Fix:** use a 16-byte layout: an 8-byte payload overlapped with `[StructLayout(LayoutKind.Explicit)]` or
stored via `BitConverter.DoubleToInt64Bits`, plus a kind tag. Booleans and handles live in the payload, and
`IsHeapAllocated` becomes `Kind == HeapObject`.

#### 8. Instructions carry a nullable operand and are read through `List<T>`

`Instruction.IntOperand` is `int?`. `GetSafeIntOperand()` checks `HasValue` on every `LoadVar`, `StoreVar`,
`Jump` and `JumpIfFalse`. The loop also reads `instructions[_ip]` through the `List<Instruction>` indexer,
which copies the 24-byte struct.

**Fix:**
- Make the operand a plain `int`, validated once when the generator emits it.
- Run the loop over an `Instruction[]` or span, using `ref readonly var instruction = ref code[_ip]`.
- Resolve string operands (function, field and method names) to integer ids at code generation, so the VM
  never hashes a name at run time. See findings 10, 11 and 6.

#### 9. Every variable read and write checks for a closure cell on the heap

`ReadVariableSlot` and `WriteVariableSlot` call `TryGetCell`, which does a heap `Get` and a type test whenever
the variable holds any heap value (list, string, map or struct). Most variables are never captured, so this
check is nearly always wasted.

**Fix:** the generator already knows which locals are captured, because it emits `MakeClosure` captures.
Either emit separate `LoadCell`/`StoreCell` instructions for captured slots, or give cells their own
`ValueKind` so the check is a tag comparison instead of a heap lookup.

#### 10. Function calls look up the address by name

`CallFn` does `_functionAddresses.TryGetValue(functionName, ...)` on every call, which hashes a string per
call. fib(25), about 250k calls, takes 23 ms.

**Fix:** emit the resolved entry address, or a function index, as the operand at code generation.

#### 11. Structs are dictionaries

Each `new P(...)` allocates a `Dictionary<string, Value>`, and each field access hashes the field name
("struct alloc 100k": 50 MB, "struct fields 300k": 68 ms).

**Fix:** struct layouts are static, so store fields in a `Value[]` and resolve field names to indexes at code
generation (`LoadField 1` instead of `LoadField "y"`).

#### 12. `&&` / `||` code generation

`a && b` compiles to `JumpIfFalse` → evaluate `b` → `Jump` → `PushConst false` → `JumpIfFalse`. That is two
extra dispatches and a constant push on every loop test, which shows in "while + && 1M": 104 ms against
68 ms for the arithmetic loop.

**Fix:** add `JumpIfFalseKeep`/`JumpIfTrueKeep` (peek instead of pop), or compile conditions in a branch
context so `&&` inside `if` and `while` jumps straight to the exit label.

### Lower impact / situational

#### 13. String concatenation in loops

"string concat 20k" takes 111 ms and allocates 388 MB. Every intermediate string is a new .NET string, and it
is also interned, which hashes the whole string again. Building a long string with `+` is quadratic in any
language with immutable strings.

**Fix:** document `list.join("")` as the idiom for building strings. If it becomes common in puzzles,
consider not interning strings created at run time. String equality already falls back to comparing
contents, but `HeapMapObject` would then need a comparer that compares string contents.

#### 14. `Map.remove` and `keys()`/`values()`

`HeapMapObject.Remove` calls `List.Remove` on the insertion-order list, which is O(n). `Values` and
`Entries` look up each key in the dictionary again. Day 1's "remove the best id three times" is fine, but
removing in a loop is O(n²).

**Fix:** keep the order in a linked list plus a node map, or mark removed entries and compact occasionally.

#### 15. `print` writes straight to the console

`Print` calls `Console.WriteLine` per value. On a real console this is unbuffered and slow for output-heavy
scripts. It isn't visible in these benchmarks, which redirect output.

**Fix:** write through a buffered `TextWriter` and flush at the end of `Execute` or when an error occurs.

#### 16. Small allocations

- `MakeArray` fills a `Value[]` and then copies it into a new `List<Value>`.
- `NewStruct` builds an argument array before building the dictionary.
- `ValuesEqual` does two heap lookups whenever two values differ, even when neither is a string.

All of these are minor once findings 1–11 are done.

### Front end

The lexer, parser, semantic analyzer and bytecode generator together take under 0.2 ms for every workload,
including the AoC solutions. No optimization is needed there. The only quadratic-looking code
(`TryRecoverFromError` calling `Kind.ToString().Contains(...)`) runs only after a parse error.

## Correctness risks noticed along the way

These are not performance issues, but they live in the same code and are worth a test before the optimization
work changes it:

- **Not all call frames are GC roots.** `EnumerateRoots` includes the operand stack, the variables and the
  *current* closure environment. It does not include the `PreviousEnvironment` saved in each `CallFrame`. If
  a closure calls a function that allocates enough to trigger a collection, and nothing else references the
  caller's environment, that environment could be freed while it is still in use. This has not been
  reproduced yet. It needs a test with a closure whose only reference is on the call stack.
- **Recursive marking** (finding 1) can overflow the .NET stack on deeply nested data.
- **The operand stack is a fixed 1024-entry array with no overflow check.** Pushing past it throws an
  `IndexOutOfRangeException` instead of a Lumi error.

## Recommended order

1. **GC policy and marking (finding 1).** It is a small change in `HeapManager`, removes the quadratic
   behaviour and the 2 GB allocation, and matters as soon as a puzzle keeps a lot of data alive.
2. **Stop allocating roots when no collection is needed (finding 2).** Only a few lines, and it removes
   allocation from almost every heap-touching instruction.
3. **Cache constants, one-character strings and prelude objects (findings 3, 4, 5).** These are the AoC grid
   hot paths. Expect day 3 to lose most of its 150 MB.
4. **Native call arguments and method resolution (finding 6).**
5. **Resolve names at code generation (findings 8, 10, 11)**, then **shrink `Value` (finding 7)** and **remove
   the cell check (finding 9)**. These are larger refactors that touch the generator and the VM together.
6. **`&&`/`||` code generation and the remaining items (findings 12–16)** as needed.

After each step, rerun `Lumi.Benchmarks` and `dotnet test Lumi.slnx`, and update the table above.

## After steps 1–3

What changed:

- **Finding 1, `HeapManager`.** After a collection, the heap now grows until at least a quarter of its slots
  are free. Marking uses an explicit work list and one cached delegate. `NeedsCollection()` lets the VM ask
  whether a collection is due without building roots.
- **Finding 2, `VirtualMachine`.** `EnsureHeapSpace(ReadOnlySpan<Value>)` replaces `Roots(...)`. The root list
  is built only when a collection actually runs. Extra roots are passed as stack-allocated spans.
- **Finding 3.** The constant pool is converted to a `Value[]` once per `Execute`, and `PushConst` is now an
  array read.
- **Finding 4.** String indexing returns cached one-character strings for ASCII.
- **Finding 5.** `File`, `Map` and `Math` are each one shared object per VM.
- **New GC roots.** The constant values, the cached strings, the prelude objects and the closure environments
  saved in call frames are now roots. The last of these closes the correctness risk listed above.
- **New tests.** `GarbageCollectionTests` (engine) and four heap tests cover collections while cached values
  are in use, heap growth, and marking a 200,000-deep chain of nested lists.

Allocations are deterministic, so they are the most reliable comparison:

| Workload | VM alloc before | VM alloc after |
| --- | ---: | ---: |
| string index 200k | 44.3 MB | 0.0 MB |
| Math prelude 300k | 75.6 MB | 16.0 MB |
| unique strings 50k | 39.0 MB | 18.7 MB |
| struct alloc 100k | 50.4 MB | 39.8 MB |
| GC: 1015 live, 100k allocs | 936.5 MB | 37.3 MB |
| GC: 2040 live, 100k allocs | 2127.9 MB | 37.8 MB |
| AoC day03 (120×120 grid) | 150.7 MB | 0.1 MB |

The timings below are medians of three alternating runs of the `master` build and this branch on the same
machine. The machine was noisy, so treat differences under about 20 % as noise.

| Workload | VM ms before | VM ms after |
| --- | ---: | ---: |
| GC: 1015 live, 100k allocs | 258 | 39 |
| GC: 2040 live, 100k allocs | 584 | 29 |
| string index 200k | 72 | 52 |
| Math prelude 300k | 95 | 78 |
| AoC day03 (120×120 grid) | 182 | 163 |

The near-full-heap case is fixed: it is 7–20× faster and no longer allocates gigabytes. Day 3 no longer
allocates, but its time barely moved. What remains is per-instruction overhead: function calls by name, `&&`
chains, 32-byte values and the cell check on every variable read. Findings 6–12 target exactly that.

## After findings 6, 10, 12 and 15

What changed:

- **Finding 12, `BytecodeGenerator`.** Conditions of `if` and `while` go through `EmitConditionJumpIfFalse`.
  `&&` and `||` there compile straight into `JumpIfFalse`/`JumpIfTrue` to the branch targets, with no
  boolean constant and no extra `Jump`. Value contexts such as `let x -> a && b` still use
  `VisitLogicalExpression`.
- **Finding 10.** `Execute` resolves every `CallFn` target once into an `int[]` indexed by instruction, so a
  call no longer hashes the function name.
- **Finding 6.**
  - Native calls with no arguments use an empty array instead of allocating one.
  - The receiver is no longer looked up twice.
  - Each call site remembers the receiver kind (and prelude name) it was validated for, so the registry
    lookup and argument-count check run once per call site. `NativeMemberDispatcher.Invoke` takes a
    `validated` flag.
  - The method-name `switch` still runs on every call. Removing it means resolving methods to ids at code
    generation, which belongs with findings 8 and 11.
- **Finding 15.** `print` appends to a `StringBuilder`, which is flushed every 8 KB and at the end of
  `Execute`. The flush happens in a `finally`, so output printed before a runtime error still appears before
  the error.
- **New tests.** `OptimizationBehaviourTests` covers:
  - truth tables and nested `&&`/`||` in `if` and `while`, compared with the value-context results;
  - short-circuit side effects;
  - the bytecode shape of a condition;
  - one call site seeing different receiver kinds;
  - output before a runtime error;
  - 5000 lines of output.

Results are medians of five runs. Each run starts a new process with one workload and the default JIT
settings, which is how `Lumi.Engine` runs a script. "Before" is the build with steps 1–3.

| Workload | VM ms before | VM ms after | Change |
| --- | ---: | ---: | ---: |
| fib(25) calls | 9.5 | 7.3 | −23 % |
| list.length() 1M | 107.6 | 65.8 | −39 % |
| Math prelude 300k | 54.5 | 38.5 | −29 % |
| map count 200k | 75.6 | 60.9 | −19 % |
| unique strings 50k | 14.7 | 11.9 | −19 % |
| AoC day03 (120×120 grid) | 122.4 | 105.6 | −14 % |
| AoC day01 (puzzle input) | 2.4 | 2.1 | −12 % |
| string index 200k | 10.1 | 16.9 | +67 % (see below) |

`list.length() 1M` now allocates 0 MB instead of 22.9 MB. The arithmetic loop, `while + &&`, list reads, struct
and GC workloads are unchanged within noise. The `while (a && b)` loop runs 4 fewer instructions per
iteration, but its time is the same; dynamic PGO was already handling the extra jumps well.

### The interpreter loop is sensitive to JIT tiering

While measuring this round, the "string index 200k" workload turned out to be bimodal. The same build runs
it in either about 10 ms or about 17 ms. Edits elsewhere in the interpreter method, even on instructions this
workload never executes, change which mode it lands in. Bisecting showed no single change responsible. The
bytecode is identical, and reverting any one of the changes on its own does not restore 10 ms.

The cause is how .NET compiles a method with a hot loop that is called only once. The loop starts in tier-0
code, is replaced by an optimized version through on-stack replacement (OSR), and dynamic PGO lays out the
huge `switch` from what it sampled. Forcing full optimization up front is much worse:

| Option | Effect |
| --- | --- |
| `[MethodImpl(MethodImplOptions.AggressiveOptimization)]` | 2–3× slower on most workloads |
| `DOTNET_TC_QuickJitForLoops=0` | `while + &&` 2× slower |

Both lose PGO, so neither is an option.

Implications:

- Benchmark one workload per process (`dotnet run -c Release --project Lumi.Benchmarks -- <filter>`) and
  repeat a few times. Running all workloads in one process gives different JIT decisions.
- Treat single-workload changes under about 20 % as unproven unless they are explained by fewer
  instructions or fewer allocations.
- Keep cold, bulky code out of the interpreter method, as `InvokeNativeMethod` now is. The structural fixes
  (findings 7–9: a smaller `Value`, plain instruction operands, no cell check on variable reads) make each
  instruction cheaper regardless of JIT layout. They are the most reliable next step.

## After findings 7–9, 11, 13, 14 and 16

What changed:

- **Finding 8: instructions.** `Instruction` stores its integer operand as a plain `int`, with
  `int.MinValue` meaning "none", which makes the struct 16 bytes instead of 24. `IntOperand` and
  `GetSafeIntOperand()` still exist for tools and tests. The VM checks once per `Execute`
  (`ValidateOperands`) that every instruction has the operands it needs, then reads `Operand` and
  `StringOperand` unchecked. The loop reads instructions by reference from the list's backing array
  (`CollectionsMarshal.AsSpan`).
- **Finding 7: `Value`.** `Value` is 16 bytes: an 8-byte number, a 4-byte payload (boolean or heap handle id)
  and a 4-byte kind. `Number` is still 0 for non-numbers, and `Bool` is false for non-booleans.
- **Finding 9: closure cells.** Cells have their own value kind (`ValueKind.Reference`, created with
  `Value.FromCell`). The check on every variable read and write is now a tag comparison; before, it was a heap
  lookup whenever the variable held a list, string, map or struct.
- **Finding 11: structs.**
  - `HeapStructObject` stores its values in a `Value[]`, with a `string[]` layout shared by all instances of a
    type.
  - `LoadField`/`StoreField` cache the last layout and field index per instruction, so a repeated access is a
    reference comparison plus an array read.
  - `NewStruct` allocates one array instead of an argument array plus a dictionary.
  - A `Fields` dictionary view is still available for printing and tests.
- **Finding 14: maps.** `HeapMapObject` keeps entries in insertion order in a list plus a key → position
  dictionary. `remove` leaves a tombstone, which makes it O(1), and the list is compacted once tombstones
  outnumber live entries. `Set` does one hash lookup instead of two.
- **Finding 16: small allocations.**
  - `MakeArray` fills the new list directly instead of copying an array.
  - `ValuesEqual` skips the heap lookups unless both values are heap objects.
- **Finding 13: strings.** `LANGUAGE_FEATURES.md` now shows `list.join("")` for building long strings. For
  20,000 pieces it takes 2.8 ms, against 121 ms for `s = s + x`.
- **New tests.** `OptimizationRound2Tests` covers:
  - one field-read instruction seeing two struct types with different field orders;
  - missing constructor arguments and printing order;
  - unknown fields;
  - removing 90 of 100 map keys (which triggers compaction) while keeping order and values;
  - a captured list variable read and replaced through its cell;
  - booleans and numbers as distinct map keys.
- **Benchmarks.** `Lumi.Benchmarks` has a new `map remove 20k` workload.

Results are medians of five runs, one process per workload, default JIT. "Before" is `feature/optimization1`
(commit 0634e70, with findings 1–6, 10, 12 and 15).

| Workload | VM ms before | VM ms after | Change | VM alloc before | VM alloc after |
| --- | ---: | ---: | ---: | ---: | ---: |
| arith loop 1M | 60.6 | 38.6 | −36 % | 0.0 MB | 0.0 MB |
| fib(25) calls | 7.5 | 5.1 | −32 % | 0.0 MB | 0.0 MB |
| while + && 1M | 33.2 | 21.2 | −36 % | 0.0 MB | 0.0 MB |
| list read 200k | 14.4 | 11.1 | −23 % | 0.1 MB | 0.1 MB |
| list.length() 1M | 96.5 | 80.9 | −16 % | 0.0 MB | 0.0 MB |
| string index 200k | 16.9 | 14.7 | −13 % | 0.0 MB | 0.0 MB |
| string concat 20k | 106.5 | 104.6 | −2 % | 383.0 MB | 383.0 MB |
| unique strings 50k | 14.3 | 11.8 | −17 % | 18.7 MB | 15.9 MB |
| map remove 20k | 42.5 | 5.6 | −87 % | 8.1 MB | 5.7 MB |
| map count 200k | 60.9 | 44.1 | −28 % | 17.1 MB | 10.9 MB |
| struct fields 300k | 46.7 | 9.2 | −80 % | 0.0 MB | 0.0 MB |
| struct alloc 100k | 17.7 | 14.6 | −18 % | 39.8 MB | 10.0 MB |
| closure calls 200k | 45.2 | 38.0 | −16 % | 0.0 MB | 0.0 MB |
| Math prelude 300k | 50.1 | 44.7 | −11 % | 16.0 MB | 11.4 MB |
| GC: 2040 live, 100k allocs | 24.7 | 20.4 | −17 % | 37.8 MB | 8.8 MB |
| AoC day03 (120×120 grid) | 108.5 | 89.4 | −18 % | 0.1 MB | 0.1 MB |
| AoC day01 (puzzle input) | 2.3 | 2.0 | −13 % | 0.7 MB | 0.5 MB |

Every workload is faster or unchanged. The string-index workload, which was bimodal after the previous
round, now lands at 10–15 ms; the instruction-level changes made the loop less dependent on JIT layout.

## Next steps

- **Method names in native calls.** These are still matched with a string `switch` on each call. Resolving
  each method to an id or delegate at code generation (or caching it per call site, like `NativeCallSite`)
  would remove the last name lookups from the hot path.
- **Superinstructions.** For example `LoadVar`+`PushConst`+`Add`+`StoreVar` → `IncrementVar`, or fused
  compare-and-jump. These cut dispatch count, which is now the main cost of tight loops.
- **A string builder type or `+=` optimization**, if string building turns out to be common in puzzles.
