# Lumi language features

This document tracks what Lumi can do today, where the rough edges still are, and which language areas are the most likely to grow next.

## Implemented today

| Area | Supported today | Notes |
| --- | --- | --- |
| Literals | Numbers, strings, booleans, `null`, `undefined` | Core literal forms are tokenized and parsed directly. |
| Variables | `let`, `var`, `const` | Optional type annotations use `:` and initialization uses `->`. |
| Expressions | Arithmetic (`+ - * / %`), comparison (`== != < > <= >=`), short-circuit `&&` / `\|\|`, ternary `cond ? a : b`, unary `-` and `!`, parentheses | `==` compares numbers, booleans, strings and tuples by value, and lists, maps, sets and structs by reference. |
| Assignment | `=` / `->`, compound `+=`, `-=`, `*=` | Targets can be variables, struct fields (`p.age`) or indexes (`xs[i]`, `grid[r][c]`, `counts[key]`). |
| Output | `print` | A string prints as plain text (`print "Part 1: " + 42` shows `Part 1: 42`); strings inside lists, maps, sets, tuples and structs keep their quotes. Booleans print as `True` / `False`. |
| Blocks and scope | `{ ... }` blocks with lexical scoping | Inner declarations can shadow outer names. |
| Conditionals | `if` / `else` | Works for both simple and nested branches. |
| Loops | `for i in start to end step n`, `for x in items`, `while (cond)`, `break`, `continue` | `step` is optional (default 1), `end` is inclusive, and a negative `step` counts down. `for x in` walks lists, strings (one-character strings), tuples, map keys and set elements. `break` / `continue` apply to the innermost loop. |
| Functions | `fn`, parameters, calls, `return`, closures, recursion | Functions can read and write top-level variables. Nested functions capture outer locals (see `CLOSURES.md`). Recursion can go 200,000 calls deep; deeper stops with a stack overflow error. |
| Structs | `struct`, fields, methods, `this`, constructors, field access and mutation | Constructors support positional and named arguments. |
| Lists | Literals, indexing, index assignment, `add`, `remove`, `removeAt`, `length`, `contains`, `indexOf`, `sort`, `reverse`, `join`, `sum`, `min`, `max` | `sort` and `reverse` work in place and return the list. |
| Strings | Indexing (`s[i]` gives a one-character string), `length`, `toInt`, `trim`, `split`, `chars`, `indexOf`, `contains`, `substring(start, end)`, `startsWith`, `endsWith`, `replace` | `split("")` splits on runs of whitespace. `toInt` parses any number. |
| Maps | `Map.create()`, `m[key]`, `m[key] = v`, `get`, `getOr`, `set`, `has`, `remove`, `keys`, `values`, `length` | Keys can be numbers, strings, booleans or tuples. A missing key reads as `undefined`. Keys keep insertion order. |
| Sets | `Set.create()`, `Set.from(items)`, `add`, `has` / `contains`, `remove`, `length`, `values` | Elements compare like map keys, keep insertion order and print as `{1, 2}`. `add` returns the set, so calls chain. `Set.from` takes a list, string, tuple, map (its keys) or set. |
| Tuples | `(a, b, ...)`, `t[i]`, `length` | Two or more items; `(x)` is still just parentheses. Immutable, compared by value, so `(r, c)` works as a map key or set element. Lists of tuples `sort` item by item. |
| Standard library | Implicit prelude globals `File` (`readText`, `readLines`, `writeText`, ...), `Map` (`create`), `Set` (`create`, `from`) and `Math` (`abs`, `min`, `max`, `floor`, `ceil`, `sqrt`, `pow`), plus `Assert` (`equal`, `isTrue`), `Clock` (`now`) and `Script` (`args`) | Available without `import`. A failed assertion stops the program with `Runtime error: Assertion failed: expected ..., got ...`. |
| Types in syntax | Primitive annotations and parameterized forms such as `list<Car>` | The syntax exists today even though the type system is still evolving. |

## Syntax snapshot

### Variables

```lumi
let x: int -> 42;
var total -> 0;
const name: str -> "Lumi";
```

### Control flow

```lumi
if (x > 10) {
    print x;
} else {
    print 0;
}

for i in 0 to 10 step 2 {
    print i;
}
```

### Functions

```lumi
fn fib(n) {
    if (n <= 1) {
        return n;
    }

    return fib(n - 1) + fib(n - 2);
}
```

### Structs and collections

```lumi
struct Person {
    name: str;
    age: int;
}

let person: Person -> new Person(name: "Alice", age: 30);
let items: list<int> -> [1, 2, 3];

items.add(4);
print items.length();
print person.age;
```

### Strings, maps and loop control

```lumi
let counts -> Map.create();
for raw in lines {
    let line -> raw.trim();
    if (line == "") { continue; }

    let id -> line.toInt();
    counts[id] = counts.getOr(id, 0) + 1;
}

let parts -> "3   4".split("");
print parts[0].toInt() + parts[1].toInt();
print Math.abs(-3);
```

### Tuples and sets

```lumi
let start -> (0, 0);
let seen -> Set.create();
seen.add(start);
print seen.has((0, 0));        // True: equal tuples are the same key

let dist -> Map.create();
dist[(2, 3)] = 5;
for key in dist {
    print key[0] + key[1];     // 5
}
```

`for x in items` reads the length on every pass, so a list that grows inside the loop is walked to the end,
which makes it a simple work queue. Maps and sets are copied first, so changing them inside the loop does not
affect it. Tuples are interned like strings: creating `(r, c)` looks the tuple up first, which costs a hash lookup.
In very hot loops a single number such as `r * cols + c` is about twice as fast as a tuple key.

See `Examples/aoc2026/` for complete Advent of Code solutions.

#### Building long strings

Strings are immutable. `s = s + x` in a loop copies the whole string on every iteration, so the total work
grows with the square of the length. For long output, collect the pieces in a list and join them once:

```lumi
let parts -> [];
for i in 0 to 9999 {
    parts.add("x");
}
let s -> parts.join("");   // one copy at the end instead of 10,000
```

### Standard-library file I/O

```lumi
File.writeText("input.txt", "1\n2\n3");
let contents: str -> File.readText("input.txt");
print contents;
```

### Ternary, assertions, timing and script arguments

```lumi
let n -> 7;
print n % 2 == 0 ? "even" : "odd";    // odd: only the chosen branch runs

Assert.equal(2 + 2, 4);               // does nothing when the values are equal
Assert.isTrue(n > 0, "n must be positive");

let start -> Clock.now();             // milliseconds; only differences between two readings mean anything
let elapsed -> Clock.now() - start;

let args -> Script.args();            // extra words after the script name on the command line
let path -> args.length() > 0 ? args[0] : "input.txt";
```

Run a script with arguments from the repository root:

```text
dotnet run -c Release --project Lumi.Engine -- day04 path/to/input.txt
```

In the interactive menu, type the arguments after the script name (`s`, then `day04 path/to/input.txt`).
A script name that matches a file name exactly wins over partial matches, so `day01` picks `day01.lumi`
rather than `day01_part2.lumi`.

## Current limits

The implementation is already end-to-end, but some language areas are still in-progress:

- keywords such as `switch`, `try`, `catch`, `async`, `await`, `import`, and `export` are reserved but not yet part of the executable feature set;
- reserved words (such as `list`, `str`, `get`, `set`) can't be used as variable or parameter names, but they can be used as method names after `.`;
- collections are useful today, and the first prelude-based standard-library APIs now exist, but the broader stdlib surface is still small;
- the type system validates common cases, but deeper generic behavior, richer inference, and more advanced user-defined type features are still ahead;
- the current runtime is intentionally simple, so there is not yet a separate optimizer, debugger, package system, or module loader.

## Feature roadmap

### Near term

| Theme | Likely work |
| --- | --- |
| Control flow | Pattern matching or `switch` for multi-way branches. |
| Diagnostics | Improve parser recovery, semantic messages, and source-span reporting so language errors are easier to debug. |
| Collections | Round out list behavior with more predictable mutation, lookup, and printing semantics. |
| Struct ergonomics | Keep improving field initialization, methods, and constructor validation. |
| Examples/docs | Grow the examples folder together with the docs so every major feature has a small reference script. |

### Medium term

| Theme | Likely work |
| --- | --- |
| Standard library | Expand the implicit prelude with string, math, collection, and additional I/O helpers. |
| Modules | Introduce `import`/`export` semantics and a file-based compilation story. |
| Tooling | Split out a dedicated CLI and expand the REPL beyond the current host program. |
| Runtime features | Add closures, lexical captures, and a more complete function story. |
| Debug support | Add bytecode dumps, source-to-bytecode mapping, and stack traces. |

### Long term

| Theme | Likely work |
| --- | --- |
| Optimization | Introduce a cleaner IR or optimization layer for constant folding, dead-code cleanup, and peephole improvements. |
| Ecosystem | Package management, reusable libraries, and a more distributable language workflow. |
| Alternate targets | Native or WebAssembly backends once the language surface is more stable. |
| Interop | Carefully scoped .NET interop for host integration and library reuse. |

### Nice to haves

These are not required for the language to mature, but they would make Lumi much nicer to use:

- pattern matching for structs and literals;
- a formatter and lint rules tailored to Lumi syntax;
- an LSP server for completion, go-to-definition, and inline diagnostics;
- a browser playground backed by the existing compiler pipeline;
- a bytecode visualizer/disassembler for learning and debugging;
- lightweight incremental compilation for faster edit-run loops;
- richer benchmarking so VM and language changes can be compared over time.
