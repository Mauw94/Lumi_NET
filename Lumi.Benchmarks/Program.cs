using System.Diagnostics;
using Lumi.Bytecode;
using Lumi.VM;

// Times each pipeline phase for a set of Lumi workloads and reports VM time and managed allocations.
// Run in Release from the repository root:  dotnet run -c Release --project Lumi.Benchmarks [filter]
// See Docs/PERFORMANCE_ANALYSIS.md for what each workload targets.

var repoRoot = FindRepoRoot();
Directory.SetCurrentDirectory(repoRoot);

var gridPath = Path.Combine(Path.GetTempPath(), "lumi_benchmark_grid.txt");
var random = new Random(1);
File.WriteAllLines(gridPath, Enumerable.Range(0, 120)
    .Select(_ => new string([.. Enumerable.Range(0, 120).Select(_ => random.NextDouble() < 0.6 ? '#' : '.')])));

var workloads = new List<(string Name, string Source)>
{
    ("arith loop 1M", "var s -> 0; for i in 0 to 999999 { s = s + i * 2 % 7; } print s;"),
    ("fib(25) calls", "fn fib(n) { if (n <= 1) { return n; } else { return fib(n - 1) + fib(n - 2); } } print fib(25);"),
    ("while + && 1M", "var i -> 0; var s -> 0; while (i < 1000000 && s >= 0) { s += 1; i += 1; } print s;"),
    ("list read 200k", "let xs -> []; for i in 0 to 999 { xs.add(i); } var s -> 0; for k in 0 to 199 { for i in 0 to 999 { s = s + xs[i]; } } print s;"),
    ("list.length() 1M", "let xs -> [1,2,3]; var s -> 0; for i in 0 to 999999 { s = s + xs.length(); } print s;"),
    ("string index 200k", "let t -> 'abcdefghijklmnopqrstuvwxyz0123456789'; var n -> 0; for k in 0 to 5555 { for i in 0 to 35 { if (t[i] == 'a') { n += 1; } } } print n;"),
    ("string concat 20k", "var s -> ''; for i in 0 to 19999 { s = s + 'x'; } print s.length();"),
    ("unique strings 50k", "let xs -> []; for i in 0 to 49999 { xs.add('k' + i); } print xs.length();"),
    ("map remove 20k", "let m -> Map.create(); for i in 0 to 19999 { m[i] = i; } for i in 0 to 19999 { m.remove(i); } print m.length();"),
    ("map count 200k","let m -> Map.create(); for i in 0 to 199999 { let k -> i % 1000; m[k] = m.getOr(k, 0) + 1; } print m.length();"),
    ("struct fields 300k", "struct P { x: int; y: int; } let p: P -> new P(1, 2); var s -> 0; for i in 0 to 299999 { p.x = p.x + 1; s = s + p.y; } print s;"),
    ("struct alloc 100k", "struct P { x: int; y: int; } var s -> 0; for i in 0 to 99999 { let p: P -> new P(i, 2); s = s + p.x; } print s;"),
    ("closure calls 200k", "fn run() { var c -> 0; fn inc() { c = c + 1; return c; } for i in 0 to 199999 { inc(); } return c; } print run();"),
    ("Math prelude 300k", "var s -> 0; for i in 0 to 299999 { s = s + Math.abs(0 - i); } print s;"),
    ("GC: 0 live, 100k allocs", GcWorkload(1)),
    ("GC: 1015 live, 100k allocs", GcWorkload(1015)),
    ("GC: 1500 live, 100k allocs", GcWorkload(1500)),
    ("GC: 2040 live, 100k allocs", GcWorkload(2040)),
    ("AoC day03 (120x120 grid)", File.ReadAllText("Examples/aoc2026/day03.lumi")
        .Replace("Examples/aoc2026/input/day03.txt", gridPath.Replace('\\', '/'))),
};

// Puzzle inputs are git-ignored; include day 1 only when the input is present.
if (File.Exists("Examples/aoc2026/input/day01.txt"))
    workloads.Add(("AoC day01 (your input)", File.ReadAllText("Examples/aoc2026/day01.lumi")));

var filter = args.Length > 0 ? args[0] : null;

Console.WriteLine($"{"workload",-28} {"parse",7} {"analyze",8} {"codegen",8} {"vm ms",8} {"vm alloc",10} {"gen0",5}  output");
foreach (var (name, source) in workloads)
{
    if (filter is not null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
        continue;

    // Run twice and report the second run, so JIT compilation is not counted.
    for (var run = 0; run < 2; run++)
    {
        var stopwatch = Stopwatch.StartNew();
        var parser = new Lumi.Parser.Parser(source);
        var ast = parser.Parse();
        var parseMs = stopwatch.Elapsed.TotalMilliseconds;

        if (parser.HasErrors)
        {
            Console.WriteLine($"{name,-28} parse errors: {string.Join("; ", parser.Errors.Select(e => e.Message))}");
            break;
        }

        stopwatch.Restart();
        var analysis = new Lumi.SemanticAnalyzer.SemanticAnalyzer().Analyze((Lumi.AST.Program)ast);
        var analyzeMs = stopwatch.Elapsed.TotalMilliseconds;

        if (!analysis.IsValid)
        {
            Console.WriteLine($"{name,-28} semantic errors: {string.Join("; ", analysis.Errors.Select(e => e.Message))}");
            break;
        }

        stopwatch.Restart();
        var bytecode = new BytecodeGenerator().Generate(ast);
        var codegenMs = stopwatch.Elapsed.TotalMilliseconds;

        var vm = new VirtualMachine();
        var output = new StringWriter();
        var originalOut = Console.Out;
        Console.SetOut(output);

        var gen0Before = GC.CollectionCount(0);
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        string? error = null;

        stopwatch.Restart();
        try
        {
            vm.Execute(bytecode);
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
        }
        var vmMs = stopwatch.Elapsed.TotalMilliseconds;

        var allocatedMb = (GC.GetAllocatedBytesForCurrentThread() - allocatedBefore) / 1024.0 / 1024.0;
        var gen0 = GC.CollectionCount(0) - gen0Before;
        Console.SetOut(originalOut);

        if (run == 1)
        {
            var result = error ?? output.ToString().Trim().Replace(Environment.NewLine, " | ");
            Console.WriteLine($"{name,-28} {parseMs,7:F2} {analyzeMs,8:F2} {codegenMs,8:F2} {vmMs,8:F1} {allocatedMb,8:F1}MB {gen0,5}  {result}");
        }
    }
}

// Keeps `live` structs reachable, then allocates 100k short-lived structs.
static string GcWorkload(int live) =>
    $"struct P {{ x: int; }} let keep -> []; for i in 0 to {live - 1} {{ keep.add(new P(i)); }} " +
    "var s -> 0; for i in 0 to 99999 { let p: P -> new P(i); s = s + p.x; } print s;";

static string FindRepoRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Lumi.slnx")))
        directory = directory.Parent;

    return directory?.FullName ?? throw new InvalidOperationException("Could not find Lumi.slnx above the benchmark binary.");
}
