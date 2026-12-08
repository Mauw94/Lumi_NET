using Lumi.AST;
using Lumi.Bytecode;
using Lumi.Bytecode.Instructions;
using Lumi.VM;

namespace Lumi.Engine.Tests;

/// <summary>
/// Behaviour that must stay the same after the round-1 optimizations: <c>&amp;&amp;</c>/<c>||</c> compiled as jumps
/// in conditions, call targets resolved once, native call sites validated once, and buffered <c>print</c>.
/// </summary>
[DoNotParallelize]
[TestClass]
public sealed class OptimizationBehaviourTests
{
    [TestMethod]
    public void LogicalConditions_InIf_MatchTruthTable()
    {
        var source = """
            let values -> [true, false];
            for i in 0 to 1 {
                for j in 0 to 1 {
                    let a -> values[i];
                    let b -> values[j];
                    var and -> 0;
                    var or -> 0;
                    if (a && b) { and = 1; }
                    if (a || b) { or = 1; }
                    print and * 10 + or;
                }
            }
            """;

        // (t,t) (t,f) (f,t) (f,f)
        Assert.AreEqual(string.Join(Environment.NewLine, "11", "1", "1", "0"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void LogicalConditions_Nested_MatchValueSemantics()
    {
        var source = """
            let values -> [true, false];
            var mismatches -> 0;
            for i in 0 to 1 {
                for j in 0 to 1 {
                    for k in 0 to 1 {
                        let a -> values[i];
                        let b -> values[j];
                        let c -> values[k];

                        let v1 -> (a || b) && c;
                        let v2 -> a || (b && c);
                        let v3 -> (a && b) || (b && c) || !a;

                        var c1 -> false;
                        var c2 -> false;
                        var c3 -> false;
                        if ((a || b) && c) { c1 = true; }
                        if (a || (b && c)) { c2 = true; }
                        if ((a && b) || (b && c) || !a) { c3 = true; }

                        if (v1 != c1 || v2 != c2 || v3 != c3) { mismatches += 1; }
                    }
                }
            }
            print mismatches;
            """;

        Assert.AreEqual("0", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void LogicalConditions_ShortCircuitInConditions()
    {
        var source = """
            var calls -> 0;
            fn touch(result) {
                calls += 1;
                return result;
            }

            if (false && touch(true)) { print 1; }
            if (true || touch(true)) { print 2; }
            if (touch(false) || touch(true)) { print 3; }
            print calls;
            """;

        Assert.AreEqual(string.Join(Environment.NewLine, "2", "3", "2"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void LogicalConditions_InWhile_StopAtFirstFalseClause()
    {
        var source = """
            var i -> 0;
            var j -> 0;
            while (i < 10 && j < 3) {
                i += 1;
                j += 1;
            }
            print i;

            var k -> 0;
            while (k < 2 || k == 5) {
                k += 1;
            }
            print k;
            """;

        Assert.AreEqual($"3{Environment.NewLine}2", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void LogicalConditions_InIf_CompileToJumpsWithoutBooleanConstants()
    {
        var bytecode = Compile("""
            var a -> true;
            var b -> false;
            if (a && b) { print 1; }
            if (a || b) { print 2; }
            """);

        Assert.IsFalse(bytecode.Instructions.Any(i => i.Kind == InstructionKind.Jump),
            "Conditions should jump straight to their targets, not through a materialised boolean.");
        Assert.AreEqual(1, bytecode.Instructions.Count(i => i.Kind == InstructionKind.JumpIfTrue));
        Assert.AreEqual(3, bytecode.Instructions.Count(i => i.Kind == InstructionKind.JumpIfFalse));
    }

    [TestMethod]
    public void NativeCallSite_ReceiverKindChanges_StillDispatchesCorrectly()
    {
        var source = """
            let things -> [[1, 2], "abc", Map.create()];
            things[2]["k"] = 1;
            for i in 0 to 2 {
                print things[i].length();
            }
            """;

        Assert.AreEqual(string.Join(Environment.NewLine, "2", "3", "1"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void NativeCallSite_InLoop_ReturnsFreshResults()
    {
        var source = """
            let xs -> [];
            var total -> 0;
            for i in 0 to 99 {
                xs.add(i);
                total = total + xs.length();
            }
            print total;
            """;

        // 1 + 2 + ... + 100
        Assert.AreEqual("5050", ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Print_OutputBeforeRuntimeError_IsStillWritten()
    {
        var source = """
            print 1;
            print 2;
            let xs -> [];
            print xs[5];
            """;

        var writer = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(writer);

        try
        {
            Assert.Throws<Exception>(() => new VirtualMachine().Execute(Compile(source)));
        }
        finally
        {
            Console.SetOut(previous);
        }

        Assert.AreEqual($"1{Environment.NewLine}2", writer.ToString().Trim());
    }

    [TestMethod]
    public void Print_LargeOutput_IsWrittenCompletelyAndInOrder()
    {
        var source = """
            for i in 0 to 4999 {
                print i;
            }
            """;

        var lines = ExecuteAndCapture(source).Split(Environment.NewLine);

        Assert.HasCount(5000, lines);
        Assert.AreEqual("0", lines[0]);
        Assert.AreEqual("2500", lines[2500]);
        Assert.AreEqual("4999", lines[4999]);
    }

    private static BytecodeResult Compile(string source)
    {
        var parser = new Parser.Parser(source);
        var ast = parser.Parse();

        if (parser.HasErrors)
            throw new InvalidOperationException($"Parsing failed: {string.Join(", ", parser.Errors)}");

        var analysisResult = new SemanticAnalyzer.SemanticAnalyzer().Analyze(ast as Program ?? throw new InvalidOperationException());
        if (analysisResult.Errors.Count > 0)
            throw new InvalidOperationException($"Semantic analysis failed: {string.Join(", ", analysisResult.Errors.Select(e => e.Message))}");

        return new BytecodeGenerator().Generate(ast);
    }

    private static string ExecuteAndCapture(string source)
    {
        var bytecode = Compile(source);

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
