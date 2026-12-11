using Lumi.AST;
using Lumi.Bytecode;
using Lumi.VM;

namespace Lumi.Engine.Tests;

/// <summary>
/// Features added on the way to V1: deep recursion, <c>for x in items</c>, tuples and sets.
/// </summary>
[DoNotParallelize]
[TestClass]
public sealed class LanguageGapTests
{
    [TestMethod]
    public void Recursion_DeeperThanTheInitialStack_Works()
    {
        // Every pending `1 + ...` keeps a value on the operand stack, so 50 000 frames need far more than its first 1024 slots.
        var source = """
            fn depth(n) {
                if (n == 0) { return 0; }
                return 1 + depth(n - 1);
            }
            print depth(2000);
            print depth(50000);
            """;

        Assert.AreEqual(Lines("2000", "50000"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Recursion_WithoutBaseCase_StopsWithStackOverflowError()
    {
        var source = """
            fn forever(n) { return 1 + forever(n + 1); }
            print forever(0);
            """;

        var error = Assert.Throws<Exception>(() => ExecuteAndCapture(source));
        StringAssert.Contains(error.Message, "Stack overflow");
    }

    [TestMethod]
    public void RecursiveFloodFill_OverALargeGrid_Works()
    {
        var source = """
            let seen -> Set.create();
            fn fill(r, c) {
                if (r < 0 || c < 0 || r >= 120 || c >= 120) { return 0; }
                if (seen.has((r, c))) { return 0; }
                seen.add((r, c));
                return 1 + fill(r + 1, c) + fill(r, c + 1) + fill(r - 1, c) + fill(r, c - 1);
            }
            print fill(0, 0);
            """;

        Assert.AreEqual("14400", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void RangeFor_WithNegativeStep_CountsDown()
    {
        var source = """
            for i in 3 to 1 step -1 { print i; }
            for i in 10 to 5 step -2 { print i; }
            for i in 1 to 3 step -1 { print "never"; }
            """;

        Assert.AreEqual(Lines("3", "2", "1", "10", "8", "6"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void RangeFor_WithComputedStep_PicksTheDirectionAtRunTime()
    {
        var source = """
            fn walk(first, last, delta) {
                let seen -> [];
                for i in first to last step delta { seen.add(i); }
                return seen;
            }
            print walk(1, 4, 1);
            print walk(4, 1, 0 - 1);
            print walk(1, 4, 0 - 1);
            """;

        Assert.AreEqual(Lines("[1, 2, 3, 4]", "[4, 3, 2, 1]", "[]"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ForIn_WalksListsStringsTuplesMapKeysAndSets()
    {
        var source = """
            for x in [3, 1, 2] { print x; }
            for c in "ab" { print c; }
            for t in (7, 8) { print t; }

            let m -> Map.create();
            m["a"] = 1;
            m["b"] = 2;
            for k in m { print k + m[k]; }

            for v in Set.from([5, 5, 6]) { print v; }
            """;

        Assert.AreEqual(Lines("3", "1", "2", "\"a\"", "\"b\"", "7", "8", "\"a1\"", "\"b2\"", "5", "6"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ForIn_SupportsBreakContinueNestingAndEmptyCollections()
    {
        var source = """
            var total -> 0;
            for i in [1, 2, 3] {
                for j in [10, 20] {
                    if (j == 20) { continue; }
                    total += i * j;
                }
                if (i == 2) { break; }
            }
            print total;

            for x in [] { print "never"; }
            print "done";
            """;

        Assert.AreEqual(Lines("30", "\"done\""), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ForIn_OverAGrowingList_VisitsTheAddedItems()
    {
        // A work queue: the length is checked on every pass.
        var source = """
            let queue -> [1];
            for v in queue {
                if (v < 5) { queue.add(v + 1); }
            }
            print queue;
            """;

        Assert.AreEqual("[1, 2, 3, 4, 5]", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ForIn_IterableIsEvaluatedOnceAndBeforeTheLoopVariable()
    {
        var source = """
            var calls -> 0;
            fn items() {
                calls += 1;
                return [1, 2, 3];
            }
            let x -> [4, 5];
            var sum -> 0;
            for x in x { sum += x; }
            for y in items() { sum += y; }
            print sum;
            print calls;
            """;

        Assert.AreEqual(Lines("15", "1"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ForIn_OverANumber_IsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ExecuteAndCapture("for x in 5 { print x; }"));
        StringAssert.Contains(error.Message, "for-in loop needs");
    }

    [TestMethod]
    public void Tuples_IndexPrintCompareByValueAndSort()
    {
        var source = """
            let p -> (1, 2);
            print p;
            print p[0] + p[1];
            print p.length();
            print p == (1, 2);
            print p == (2, 1);
            print ((1, "a"), true);

            let points -> [(2, 1), (1, 5), (1, 2)];
            points.sort();
            print points;
            """;

        Assert.AreEqual(
            Lines("(1, 2)", "3", "2", "True", "False", "((1, \"a\"), True)", "[(1, 2), (1, 5), (2, 1)]"),
            ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Tuples_WorkAsMapKeys()
    {
        var source = """
            let dist -> Map.create();
            dist[(3, 4)] = 7;
            let r -> 3;
            print dist[(r, r + 1)];
            print dist.has((4, 3));
            """;

        Assert.AreEqual(Lines("7", "False"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Tuples_CannotBeChanged()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ExecuteAndCapture("let p -> (1, 2); p[0] = 3;"));
        StringAssert.Contains(error.Message, "Tuples cannot be changed");

        // Through an untyped parameter the analyzer can't tell, so the VM stops it.
        var runtimeError = Assert.Throws<Exception>(() => ExecuteAndCapture("fn f(t) { t[0] = 1; } f((1, 2));"));
        StringAssert.Contains(runtimeError.Message, "Tuples cannot be changed");
    }

    [TestMethod]
    public void Tuples_StayEqualAcrossGarbageCollections()
    {
        // Creates enough short-lived tuples to force several collections while the set holds the live ones.
        var source = """
            let s -> Set.create();
            for i in 0 to 99999 {
                s.add((i % 500, i % 7));
                let junk -> (i, i + 1, "x");
            }
            print s.length();
            print s.has((499, 499 % 7));
            print s.has((1, 2));
            """;

        Assert.AreEqual(Lines("3500", "True", "True"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Sets_AddHasRemoveLengthValuesAndPrint()
    {
        var source = """
            let s -> Set.create();
            s.add(1).add(2).add(1);
            print s.length();
            print s.has(2);
            print s.contains(3);
            print s.remove(1);
            print s.remove(1);
            print s;
            print s.values();

            print Set.from([3, 1, 3, 2]);
            print Set.from("abca").length();
            """;

        Assert.AreEqual(
            Lines("2", "True", "False", "True", "False", "{2}", "[2]", "{3, 1, 2}", "3"),
            ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Sets_RejectUnknownMethods()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ExecuteAndCapture("let s -> Set.create(); s.push(1);"));
        StringAssert.Contains(error.Message, "Unknown set method");
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static string ExecuteAndCapture(string source)
    {
        var parser = new Parser.Parser(source);
        var ast = parser.Parse();

        if (parser.HasErrors)
            throw new InvalidOperationException($"Parsing failed: {string.Join(", ", parser.Errors)}");

        var analysisResult = new SemanticAnalyzer.SemanticAnalyzer().Analyze(ast as Program ?? throw new InvalidOperationException());
        if (analysisResult.Errors.Count > 0)
            throw new InvalidOperationException($"Semantic analysis failed: {string.Join(", ", analysisResult.Errors.Select(e => e.Message))}");

        var bytecode = new BytecodeGenerator().Generate(ast);

        var writer = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(writer);

        try
        {
            new VirtualMachine().Execute(bytecode);
        }
        finally
        {
            Console.SetOut(previous);
        }

        return writer.ToString().Trim();
    }
}
