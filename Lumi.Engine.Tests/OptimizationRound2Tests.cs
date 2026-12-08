using Lumi.AST;
using Lumi.Bytecode;
using Lumi.VM;

namespace Lumi.Engine.Tests;

/// <summary>
/// Behaviour that must stay the same after the round-2 optimizations: 16-byte values with tagged closure cells,
/// array-backed structs with per-instruction field caches, and maps with O(1) removal.
/// </summary>
[DoNotParallelize]
[TestClass]
public sealed class OptimizationRound2Tests
{
    [TestMethod]
    public void FieldAccess_SameInstructionSeesStructsWithDifferentLayouts()
    {
        var source = """
            struct A { x: int; y: int; }
            struct B { y: int; x: int; }

            fn getX(p) {
                return p.x;
            }

            let a -> new A(1, 2);
            let b -> new B(3, 4);
            print getX(a) + getX(b) * 10;
            print getX(a) + getX(b) * 10;

            // Field assignment needs a statically known struct type, so each store instruction sees one layout.
            a.x = 7;
            b.x = 8;
            print a.x;
            print a.y;
            print b.x;
            print b.y;
            """;

        Assert.AreEqual(string.Join(Environment.NewLine, "41", "41", "7", "2", "8", "3"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Struct_MissingConstructorArguments_AreUndefinedAndPrintInFieldOrder()
    {
        var source = """
            struct P { a: int; b: int; c: int; }
            let p -> new P(1);
            print p.b;
            p.c = 3;
            print p;
            """;

        var lines = ExecuteAndCapture(source).Split(Environment.NewLine);

        Assert.AreEqual("undefined", lines[0]);
        Assert.AreEqual("{a: 1, b: undefined, c: 3}", lines[1]);
    }

    [TestMethod]
    public void Struct_UnknownField_StillFails()
    {
        var source = """
            struct P { x: int; }
            fn read(p) { return p.missing; }
            print read(new P(1));
            """;

        Assert.Throws<Exception>(() => ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Map_RemoveManyKeys_KeepsInsertionOrderAndValues()
    {
        var source = """
            let m -> Map.create();
            for i in 0 to 99 { m[i] = i * 2; }
            for i in 0 to 89 { m.remove(i); }
            m[5] = 10;
            print m.length();
            print m.keys();
            print m[95];
            print m.has(3);
            """;

        var lines = ExecuteAndCapture(source).Split(Environment.NewLine);

        Assert.AreEqual("11", lines[0]);
        Assert.AreEqual("[90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 5]", lines[1]);
        Assert.AreEqual("190", lines[2]);
        Assert.AreEqual("False", lines[3]);
    }

    [TestMethod]
    public void Closures_CapturedListVariable_ReadsAndWritesThroughCell()
    {
        var source = """
            fn run() {
                var items -> [1, 2];
                fn add(x) {
                    items.add(x);
                    return items.length();
                }
                fn replace() {
                    items = [9];
                    return 0;
                }
                add(3);
                print items;
                replace();
                print items;
                return add(4);
            }
            print run();
            """;

        Assert.AreEqual(string.Join(Environment.NewLine, "[1, 2, 3]", "[9]", "2"), ExecuteAndCapture(source));
    }

    [TestMethod]
    public void Booleans_And_Numbers_KeepTheirSemanticsAsMapKeysAndInConditions()
    {
        var source = """
            let m -> Map.create();
            m[true] = 'yes';
            m[1] = 'one';
            m[0] = 'zero';
            m[false] = 'no';
            print m.length();
            print m[true] + m[false] + m[1] + m[0];
            print true == 1;
            print false == 0;
            if (!false) { print 'not false'; }
            """;

        Assert.AreEqual(string.Join(Environment.NewLine, "4", "\"yesnoonezero\"", "False", "False", "\"not false\""), ExecuteAndCapture(source));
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
