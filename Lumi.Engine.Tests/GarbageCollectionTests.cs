using Lumi.AST;
using Lumi.Bytecode;
using Lumi.VM;

namespace Lumi.Engine.Tests;

/// <summary>
/// Scripts that allocate well past the VM's initial heap (1024 slots), so garbage collection runs while
/// cached values (string constants, one-character strings, prelude objects) and closure environments are in use.
/// </summary>
[DoNotParallelize]
[TestClass]
public sealed class GarbageCollectionTests
{
    [TestMethod]
    public void StringConstants_StayValidAcrossCollections()
    {
        var source = """
            struct P { x: int; }
            var matches -> 0;
            for i in 0 to 4999 {
                let p: P -> new P(i);
                let label -> "item";
                if (label == "item") { matches += 1; }
            }
            print matches;
            print "item";
            """;

        Assert.AreEqual($"5000{Environment.NewLine}\"item\"", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void StringIndexing_CachedCharactersStayValidAcrossCollections()
    {
        var source = """
            struct P { x: int; }
            let row -> "#.#..#";
            var trees -> 0;
            for i in 0 to 2999 {
                let p: P -> new P(i);
                if (row[i % 6] == "#") { trees += 1; }
            }
            print trees;
            print row[0] + row[1] + row[2];
            """;

        Assert.AreEqual($"1500{Environment.NewLine}\"#.#\"", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void StringIndexing_NonAsciiCharacters_StillWork()
    {
        var source = """
            let word -> "héllo";
            print word[1];
            print word[1] == "é";
            """;

        Assert.AreEqual($"\"é\"{Environment.NewLine}True", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void PreludeObjects_AreReusedAndSurviveCollections()
    {
        var source = """
            struct P { x: int; }
            var total -> 0;
            let counts -> Map.create();
            for i in 0 to 2999 {
                let p: P -> new P(i);
                total = total + Math.abs(0 - 1);
                counts[i % 3] = counts.getOr(i % 3, 0) + 1;
            }
            print total;
            print counts[0];
            """;

        Assert.AreEqual($"3000{Environment.NewLine}1000", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ManyLiveObjects_GrowTheHeapAndKeepEveryValue()
    {
        var source = """
            struct P { x: int; }
            let keep -> [];
            for i in 0 to 2039 { keep.add(new P(i)); }
            var garbage -> 0;
            for i in 0 to 9999 {
                let p: P -> new P(i);
                garbage = garbage + 1;
            }
            var sum -> 0;
            for i in 0 to keep.length() - 1 { sum = sum + keep[i].x; }
            print sum;
            print garbage;
            """;

        // 0 + 1 + ... + 2039
        Assert.AreEqual($"2079780{Environment.NewLine}10000", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ClosureEnvironment_SurvivesCollectionsInCalledFunctions()
    {
        var source = """
            struct P { x: int; }

            fn churn() {
                for i in 0 to 2999 {
                    let p: P -> new P(i);
                }
                return 0;
            }

            fn run() {
                var greeting -> "hello";
                fn speak() {
                    churn();
                    return greeting + " world";
                }
                return speak();
            }

            print run();
            """;

        Assert.AreEqual("\"hello world\"", ExecuteAndCapture(source));
    }

    private static string ExecuteAndCapture(string source)
    {
        var parser = new Parser.Parser(source);
        var ast = parser.Parse();

        if (parser.HasErrors)
            throw new InvalidOperationException($"Parsing failed: {string.Join(", ", parser.Errors)}");

        var analysisResult = new SemanticAnalyzer.SemanticAnalyzer().Analyze(ast as Program ?? throw new InvalidOperationException());
        if (analysisResult.Errors.Count > 0)
            throw new InvalidOperationException($"Semantic analysis failed: {string.Join(", ", analysisResult.Errors.Select(e => e.Message))}");

        var bytecodeResult = new BytecodeGenerator().Generate(ast);

        var writer = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(writer);

        try
        {
            new VirtualMachine().Execute(bytecodeResult);
        }
        finally
        {
            Console.SetOut(previous);
        }

        return writer.ToString().Trim();
    }
}
