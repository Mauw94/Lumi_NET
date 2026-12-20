using Lumi.AST;
using Lumi.Bytecode;
using Lumi.VM;
using Microsoft.Extensions.DependencyInjection;

namespace Lumi.Engine.Tests;

/// <summary>
/// Features the Advent of Code template relies on: the ternary operator, Assert, Clock, Script.args()
/// and printing strings without quotes.
/// </summary>
[DoNotParallelize]
[TestClass]
public sealed class AocTemplateFeatureTests
{
    [TestMethod]
    public void Ternary_PicksABranch_AndNestsToTheRight()
    {
        var source = """
            let n -> 5;
            print n > 3 ? "big" : "small";
            print n > 9 ? "huge" : n > 3 ? "big" : "small";
            var label -> n % 2 == 0 ? "even" : "odd";
            print label;
            print (n < 0 ? 0 - n : n) + 1;
            """;

        Assert.AreEqual(Lines("big", "big", "odd", "6"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Ternary_OnlyEvaluatesTheChosenBranch()
    {
        var source = """
            var calls -> 0;
            fn bump() { calls += 1; return calls; }
            let a -> true ? 1 : bump();
            let b -> false ? bump() : 2;
            print calls;
            """;

        Assert.AreEqual("0", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Ternary_ResultTypeIsKnown_WhenBothBranchesAgree()
    {
        // Both branches are lists, so `.length()` on the result type-checks as a list method.
        var source = """
            let useFirst -> false;
            let picked -> useFirst ? [1] : [1, 2, 3];
            print picked.length();
            """;

        Assert.AreEqual("3", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void AssertEqual_Passes_OnEqualValues_IncludingStringsAndTuples()
    {
        var source = """
            Assert.equal(2 + 2, 4);
            Assert.equal("a" + "b", "ab");
            Assert.equal((1, 2), (1, 2));
            Assert.isTrue(3 > 2, "three is bigger");
            print "ok";
            """;

        Assert.AreEqual("ok", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void AssertEqual_Fails_WithExpectedAndActualInTheMessage()
    {
        var error = Assert.Throws<VirtualMachineError>(() => ExecuteAndCapture("Assert.equal(10, 11);"));

        Assert.AreEqual("Assertion failed: expected 11, got 10", error.Message);
    }

    [TestMethod]
    public void AssertIsTrue_Fails_WithTheGivenMessage()
    {
        var error = Assert.Throws<VirtualMachineError>(() => ExecuteAndCapture("Assert.isTrue(1 > 2, \"one is not bigger\");"));

        Assert.AreEqual("Assertion failed: one is not bigger", error.Message);
    }

    [TestMethod]
    public void ClockNow_MovesForward()
    {
        var source = """
            let start -> Clock.now();
            var total -> 0;
            for i in 1 to 20000 { total += i; }
            let elapsed -> Clock.now() - start;
            print elapsed >= 0;
            """;

        Assert.AreEqual("True", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void ScriptArgs_ReturnsTheExtraCommandLineWords()
    {
        var source = """
            let args -> Script.args();
            print args.length();
            print args[0];
            print args.length() > 1 ? args[1] : "none";
            """;

        Assert.AreEqual(Lines("2", "input.txt", "fast"), ExecuteAndCapture(source, ["input.txt", "fast"]));
        Assert.AreEqual("0", ExecuteAndCapture("print Script.args().length();"));
    }

    [TestMethod]
    public void Print_ShowsStringsWithoutQuotes_ButKeepsThemInsideCollections()
    {
        var source = """
            print "Part 1: " + 42;
            print ["a", "b c"];
            print ("x", 1);
            """;

        Assert.AreEqual(Lines("Part 1: 42", "[\"a\", \"b c\"]", "(\"x\", 1)"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Pipeline_ReportsRuntimeErrors_WithoutAStackTrace()
    {
        using var writer = new StringWriter();
        var services = new ServiceCollection();
        services.AddLumiEngine();
        var pipeline = services.BuildServiceProvider().GetRequiredService<ExecutionPipeline>();


        var succeeded = pipeline.TryExecute("Assert.equal(1, 2);", new VirtualMachine(), new BytecodeGenerator(), new SemanticAnalyzer.SemanticAnalyzer(), writer);

        Assert.IsFalse(succeeded);
        Assert.AreEqual("Runtime error: Assertion failed: expected 2, got 1", writer.ToString().Trim());
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static string ExecuteAndCapture(string source, string[]? scriptArguments = null)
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
            new VirtualMachine { ScriptArguments = scriptArguments ?? [] }.Execute(bytecode);
        }
        finally
        {
            Console.SetOut(previous);
        }

        return writer.ToString().TrimEnd();
    }
}
