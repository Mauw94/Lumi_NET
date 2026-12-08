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

Each script prints its part 1 answer. All three give the expected answers on the examples in the puzzle text.
