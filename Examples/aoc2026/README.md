# Advent of Code 2026 in Lumi

Solutions to AoC 2026 puzzles, written to find and fill gaps in the language on the way to V1.

| Day | Script | Uses |
| --- | --- | --- |
| 1 | `day01.lumi` | `File.readLines`, `toInt`, `Map`, `for x in`, `continue` |
| 1, part 2 | `day01_part2.lumi` | same as part 1, picking the minimum count three times |
| 2 | `day02.lumi` | `for letter in` a string, `indexOf`, `%` |
| 2, part 2 | `day02_part2.lumi` | list literal as a counter table, `list[i] += 1`, nested `while` |
| 3 | `day03.lumi` | grids of strings, functions reading globals, `while`, `&&` |
| 3, part 2 | `day03_part2.lumi` | `(row, col)` tuples, `Set`, `&&` |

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
| day01 / day01_part2 | ~3 ms | ~8–10 ms |
| day02 / day02_part2 | ~1 ms | ~3–4 ms |
| day03 | ~16 ms | ~100 ms |
| day03_part2 | ~210 ms | ~1.3 s |

`day03_part2` checks about 1.4 million tree pairs. It keeps the trees as `(row, col)` tuples in a list and a set,
which reads well but costs a little: an earlier version with a flat `row * cols + col` lookup list ran in
about 100 ms. `dotnet run --project Lumi.Engine` builds Debug, which is 6–9x slower
on hot loops; use `-c Release` for the heavier puzzles.

## Workarounds these puzzles needed

Fixed since: `for x in items`, tuples and sets (the scripts use them now), and recursion deeper than about
1,000 calls, which used to crash.

Still open:

- No way to create a list of N zeros: build it with `add` in a loop.
- No sort with a key or comparator: day 1 picks the minimum (or maximum) count three times instead of sorting.
- `/` always gives a fraction (`7 / 2` is `3.5`); integer division needs `Math.floor`.
