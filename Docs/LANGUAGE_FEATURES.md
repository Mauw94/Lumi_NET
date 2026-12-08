# Lumi language features

This document tracks what Lumi can do today, where the rough edges still are, and which language areas are the most likely to grow next.

## Implemented today

| Area | Supported today | Notes |
| --- | --- | --- |
| Literals | Numbers, strings, booleans, `null`, `undefined` | Core literal forms are tokenized and parsed directly. |
| Variables | `let`, `var`, `const` | Optional type annotations use `:` and initialization uses `->`. |
| Expressions | Arithmetic (`+ - * / %`), comparison (`== != < > <= >=`), short-circuit `&&` / `\|\|`, unary `-` and `!`, parentheses | `==` compares numbers, booleans and strings by value, and lists, maps and structs by reference. |
| Assignment | `=` / `->`, compound `+=`, `-=`, `*=` | Targets can be variables, struct fields (`p.age`) or indexes (`xs[i]`, `grid[r][c]`, `counts[key]`). |
| Output | `print` | Simple built-in output statement. |
| Blocks and scope | `{ ... }` blocks with lexical scoping | Inner declarations can shadow outer names. |
| Conditionals | `if` / `else` | Works for both simple and nested branches. |
| Loops | `for i in start to end step n`, `while (cond)`, `break`, `continue` | `step` is optional and `end` is inclusive. `break` / `continue` apply to the innermost loop. |
| Functions | `fn`, parameters, calls, `return`, closures | Functions can read and write top-level variables. Nested functions capture outer locals (see `CLOSURES.md`). |
| Structs | `struct`, fields, methods, `this`, constructors, field access and mutation | Constructors support positional and named arguments. |
| Lists | Literals, indexing, index assignment, `add`, `remove`, `removeAt`, `length`, `contains`, `indexOf`, `sort`, `reverse`, `join`, `sum`, `min`, `max` | `sort` and `reverse` work in place and return the list. |
| Strings | Indexing (`s[i]` gives a one-character string), `length`, `toInt`, `trim`, `split`, `chars`, `indexOf`, `contains`, `substring(start, end)`, `startsWith`, `endsWith`, `replace` | `split("")` splits on runs of whitespace. `toInt` parses any number. |
| Maps | `Map.create()`, `m[key]`, `m[key] = v`, `get`, `getOr`, `set`, `has`, `remove`, `keys`, `values`, `length` | Keys can be numbers, strings or booleans. A missing key reads as `undefined`. Keys keep insertion order. |
| Standard library | Implicit prelude globals `File` (`readText`, `readLines`, `writeText`, ...), `Map` (`create`) and `Math` (`abs`, `min`, `max`, `floor`, `ceil`, `sqrt`, `pow`) | Available without `import`. |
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
for i in 0 to lines.length() - 1 {
    let line -> lines[i].trim();
    if (line == "") { continue; }

    let id -> line.toInt();
    counts[id] = counts.getOr(id, 0) + 1;
}

let parts -> "3   4".split("");
print parts[0].toInt() + parts[1].toInt();
print Math.abs(-3);
```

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

## Current limits

The implementation is already end-to-end, but some language areas are still in-progress:

- keywords such as `switch`, `try`, `catch`, `async`, `await`, `import`, and `export` are reserved but not yet part of the executable feature set;
- there is no `for x in list` loop yet; iterate with `for i in 0 to xs.length() - 1`;
- reserved words (such as `list`, `str`, `get`, `set`) can't be used as variable or parameter names, but they can be used as method names after `.`;
- collections are useful today, and the first prelude-based standard-library APIs now exist, but the broader stdlib surface is still small;
- the type system validates common cases, but deeper generic behavior, richer inference, and more advanced user-defined type features are still ahead;
- the current runtime is intentionally simple, so there is not yet a separate optimizer, debugger, package system, or module loader.

## Feature roadmap

### Near term

| Theme | Likely work |
| --- | --- |
| Control flow | Add `for x in collection` iteration and `else if` ergonomics. |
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
