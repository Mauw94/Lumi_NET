# Advent of Code 2026 in Lumi

Solutions to AoC 2026 puzzles, written to find and fill gaps in the language on the way to V1.

| Day | Script | Uses |
| --- | --- | --- |
| 1 | `day01.lumi` | `File.readLines`, `toInt`, `Map`, `continue` |
| 2 | `day02.lumi` | string indexing, `indexOf`, `%` |
| 3 | `day03.lumi` | grids of strings, functions reading globals, `while`, `&&` |

## Running

Puzzle inputs are personal, and Advent of Code asks people not to publish them, so `input/` is git-ignored.
Save your input as `Examples/aoc2026/input/dayNN.txt`, then run the engine from the repository root
(the scripts open their input with a path relative to the root):

```text
dotnet run --project Lumi.Engine
s
day01
```

Each script prints one answer. All six give the expected answers on every example in the puzzle text.

## Timings

Measured in-process on the real inputs (median of warm runs, start-up and JIT excluded; the first run of a
process adds roughly 70–100 ms):

| Script | Release | Debug |
| --- | --- | --- |
| day01 / day01_part2 | ~4–5 ms | ~8–10 ms |
| day02 / day02_part2 | ~1–2 ms | ~3–4 ms |
| day03 | ~21 ms | ~100 ms |
| day03_part2 | ~125 ms | ~1.1 s |

`day03_part2` checks about 1.4 million tree pairs, roughly 50 bytecode instructions each, so it runs at about
1.7 ns per instruction in Release. `dotnet run --project Lumi.Engine` builds Debug, which is about 9x slower
on hot loops; use `-c Release` for the heavier puzzles.

## Workarounds these puzzles needed

- No `for x in list`: every loop is `for i in 0 to xs.length() - 1` plus an index.
- No set or tuple type: points become a flat `row * cols + col` index into a 0/1 list, or parallel lists
  (`treeRows`, `treeCols`). A `Map` with `"r,c"` string keys works too, but builds a string per lookup.
- No way to create a list of N zeros: the grid lookup is built with `add` in the parsing loop.
- No sort with a key or comparator: day 1 picks the minimum (or maximum) count three times instead of sorting.
- `/` always gives a fraction (`7 / 2` is `3.5`); integer division needs `Math.floor`.
