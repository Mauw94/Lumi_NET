using Lumi.AST;
using Lumi.Bytecode;
using Lumi.VM;

namespace Lumi.Engine.Tests;

/// <summary>
/// End-to-end tests for the language features needed to solve Advent of Code style puzzles:
/// operators, string handling, index assignment, loop control and maps.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AdventOfCodeFeatureTests
{
    [TestMethod]
    [DataRow("print \"a\" == \"b\";", "False")]
    [DataRow("print \"a\" == \"a\";", "True")]
    [DataRow("print \"a\" != \"b\";", "True")]
    [DataRow("print 1 == 1;", "True")]
    [DataRow("print 1 != 1;", "False")]
    [DataRow("print 5 >= 5;", "True")]
    [DataRow("print 4 >= 5;", "False")]
    [DataRow("print true == false;", "False")]
    [DataRow("let xs -> [1]; let ys -> xs; print xs == ys;", "True")]
    [DataRow("print [1] == [1];", "False")]
    public void Equality_And_Comparison_Operators(string source, string expected)
        => AssertOutput(source, expected);

    [TestMethod]
    [DataRow("print true && false;", "False")]
    [DataRow("print true && true;", "True")]
    [DataRow("print false || true;", "True")]
    [DataRow("print false || false;", "False")]
    [DataRow("print !false;", "True")]
    [DataRow("print !(1 < 2);", "False")]
    [DataRow("print (1 + 2) * 3;", "9")]
    public void Logical_Operators_And_Parentheses(string source, string expected)
        => AssertOutput(source, expected);

    [TestMethod]
    public void Logical_Operators_Short_Circuit()
    {
        // The right side would fail (index out of range) if it were evaluated.
        var source = """
            let xs -> [1];
            print false && xs[5] == 1;
            print true || xs[5] == 1;
            """;

        AssertOutput(source, "False", "True");
    }

    [TestMethod]
    public void Compound_Assignment_Operators()
    {
        var source = """
            var x -> 10;
            x += 5;
            x -= 3;
            x *= 2;
            print x;
            """;

        AssertOutput(source, "24");
    }

    [TestMethod]
    public void Large_Whole_Numbers_Print_Without_Exponent()
        => AssertOutput("print 123456789 * 1000000;", "123456789000000");

    [TestMethod]
    public void String_Indexing_Returns_Single_Character()
        => AssertOutput("let s -> \"roygbv\"; print s[2]; print s[2] == \"y\";", "\"y\"", "True");

    [TestMethod]
    [DataRow("print \"abc\".length();", "3")]
    [DataRow("print \" 42 \".toInt() + 1;", "43")]
    [DataRow("print \"-7\".toInt();", "-7")]
    [DataRow("print \"  x \".trim();", "\"x\"")]
    [DataRow("print \"a,b,,c\".split(\",\");", "[\"a\", \"b\", \"\", \"c\"]")]
    [DataRow("print \"1   2  3\".split(\"\");", "[\"1\", \"2\", \"3\"]")]
    [DataRow("print \"ab\".chars();", "[\"a\", \"b\"]")]
    [DataRow("print \"roygbv\".indexOf(\"g\");", "3")]
    [DataRow("print \"roygbv\".indexOf(\"x\");", "-1")]
    [DataRow("print \"abcdef\".substring(1, 3);", "\"bc\"")]
    [DataRow("print \"abc\".contains(\"bc\");", "True")]
    [DataRow("print \"abc\".startsWith(\"ab\");", "True")]
    [DataRow("print \"abc\".endsWith(\"ab\");", "False")]
    [DataRow("print \"a-b-c\".replace(\"-\", \"+\");", "\"a+b+c\"")]
    public void String_Methods(string source, string expected)
        => AssertOutput(source, expected);

    [TestMethod]
    public void Methods_On_Untyped_Values_Are_Resolved_At_Runtime()
    {
        var source = """
            fn size(value) { return value.length(); }
            let lines -> "ab cd".split(" ");
            print size(lines);
            print size("hello");
            print lines[1].length();
            """;

        AssertOutput(source, "2", "5", "2");
    }

    [TestMethod]
    public void List_Index_Assignment()
    {
        var source = """
            let xs -> [1, 2, 3];
            xs[0] = 10;
            xs[2] += 5;
            print xs;
            """;

        AssertOutput(source, "[10, 2, 8]");
    }

    [TestMethod]
    public void Nested_List_Index_Assignment_For_Grids()
    {
        var source = """
            let grid -> [[0, 0], [0, 0]];
            grid[1][0] = 7;
            print grid;
            """;

        AssertOutput(source, "[[0, 0], [7, 0]]");
    }

    [TestMethod]
    public void List_Index_Assignment_Out_Of_Range_Throws()
    {
        var exception = Assert.Throws<Exception>(() => Execute("let xs -> [1]; xs[3] = 2;"));

        StringAssert.Contains(exception.Message, "out of range");
    }

    [TestMethod]
    [DataRow("print [3, 1, 2].sort();", "[1, 2, 3]")]
    [DataRow("print [\"b\", \"c\", \"a\"].sort();", "[\"a\", \"b\", \"c\"]")]
    [DataRow("print [1, 2, 3].reverse();", "[3, 2, 1]")]
    [DataRow("print [1, 2, 3].sum();", "6")]
    [DataRow("print [4, 9, 2].min();", "2")]
    [DataRow("print [4, 9, 2].max();", "9")]
    [DataRow("print [1, 2, 3].join(\",\");", "\"1,2,3\"")]
    [DataRow("print [5, 6, 7].indexOf(6);", "1")]
    [DataRow("let xs -> [5, 6, 7]; print xs.removeAt(0); print xs;", "5\n[6, 7]")]
    [DataRow("print [\"a\", \"b\"].contains(\"b\");", "True")]
    public void List_Methods(string source, string expected)
        => AssertOutput(source, expected.Split('\n'));

    [TestMethod]
    public void Break_Exits_For_Loop()
    {
        var source = """
            var last -> 0;
            for i in 0 to 100 {
                if (i == 3) { break; }
                last = i;
            }
            print last;
            """;

        AssertOutput(source, "2");
    }

    [TestMethod]
    public void Continue_Skips_To_Next_For_Iteration()
    {
        var source = """
            var total -> 0;
            for i in 1 to 6 {
                if (i % 2 == 0) { continue; }
                total += i;
            }
            print total;
            """;

        AssertOutput(source, "9");
    }

    [TestMethod]
    public void Break_And_Continue_In_While_Loop()
    {
        var source = """
            var i -> 0;
            var odd -> 0;
            while (true) {
                i += 1;
                if (i > 9) { break; }
                if (i % 2 == 0) { continue; }
                odd += 1;
            }
            print odd;
            """;

        AssertOutput(source, "5");
    }

    [TestMethod]
    public void Break_Only_Exits_Innermost_Loop()
    {
        var source = """
            var count -> 0;
            for i in 1 to 3 {
                for j in 1 to 3 {
                    if (j == 2) { break; }
                    count += 1;
                }
            }
            print count;
            """;

        AssertOutput(source, "3");
    }

    [TestMethod]
    public void Break_Outside_Loop_Is_A_Semantic_Error()
    {
        var output = ExecuteAndCapture("break;");

        StringAssert.StartsWith(output, "Semantic errors:");
    }

    [TestMethod]
    public void Map_Index_And_Methods()
    {
        var source = """
            let m -> Map.create();
            m["a"] = 1;
            m["a"] += 1;
            m.set("b", 5);
            print m;
            print m["a"];
            print m.has("b");
            print m.has("c");
            print m.get("c") == undefined;
            print m.getOr("c", 0);
            print m.keys();
            print m.values();
            print m.length();
            print m.remove("a");
            print m;
            """;

        AssertOutput(source,
            "{\"a\": 2, \"b\": 5}", "2", "True", "False", "True", "0",
            "[\"a\", \"b\"]", "[2, 5]", "2", "True", "{\"b\": 5}");
    }

    [TestMethod]
    public void Map_Keys_Built_At_Runtime_Match_Literal_Keys()
    {
        var source = """
            let m: map -> Map.create();
            m["x" + "1"] = 3;
            print m["x1"];
            m[42] = "n";
            print m[40 + 2];
            """;

        AssertOutput(source, "3", "\"n\"");
    }

    [TestMethod]
    [DataRow("print Math.abs(-3);", "3")]
    [DataRow("print Math.min(2, 9);", "2")]
    [DataRow("print Math.max(2, 9);", "9")]
    [DataRow("print Math.floor(7 / 2);", "3")]
    [DataRow("print Math.ceil(7 / 2);", "4")]
    [DataRow("print Math.sqrt(16);", "4")]
    [DataRow("print Math.pow(2, 10);", "1024")]
    public void Math_Prelude(string source, string expected)
        => AssertOutput(source, expected);

    [TestMethod]
    public void Many_Allocations_Grow_The_Heap()
    {
        var source = """
            let items -> [];
            for i in 0 to 4999 {
                items.add("item" + i);
            }
            print items.length();
            print items[4999];
            """;

        AssertOutput(source, "5000", "\"item4999\"");
    }

    [TestMethod]
    public void Functions_Read_And_Write_Top_Level_Variables()
    {
        var source = """
            let grid -> ["#.", ".#"];
            var hits -> 0;
            fn isTree(r, c) {
                let row -> grid[r];
                return row[c] == "#";
            }
            fn record() { hits += 1; }
            for r in 0 to 1 {
                for c in 0 to 1 {
                    if (isTree(r, c)) { record(); }
                }
            }
            print hits;
            """;

        AssertOutput(source, "2");
    }

    [TestMethod]
    public void Closures_Read_Top_Level_Variables()
    {
        var source = """
            let base -> 10;
            fn makeAdder(n) {
                fn add(x) { return base + n + x; }
                return add;
            }
            let add5 -> makeAdder(5);
            print add5(1);
            """;

        AssertOutput(source, "16");
    }

    [TestMethod]
    public void Null_And_Undefined_Literals()
        => AssertOutput("print null; print undefined;", "null", "undefined");

    private static void AssertOutput(string source, params string[] expectedLines)
    {
        var output = ExecuteAndCapture(source);
        var lines = output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        CollectionAssert.AreEqual(expectedLines, lines, $"Output was:{Environment.NewLine}{output}");
    }

    private static void Execute(string source)
    {
        var parser = new Lumi.Parser.Parser(source);
        var ast = parser.Parse();
        var bytecodeResult = new BytecodeGenerator().Generate(ast);
        new VirtualMachine().Execute(bytecodeResult);
    }

    private static string ExecuteAndCapture(string source)
    {
        var originalOut = Console.Out;
        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            var parser = new Lumi.Parser.Parser(source);
            var ast = parser.Parse();

            if (parser.HasErrors)
                return $"Parse errors: {string.Join(", ", parser.Errors)}";

            if (ast is Program program)
            {
                var semanticAnalyzer = new Lumi.SemanticAnalyzer.SemanticAnalyzer();
                var analysisResult = semanticAnalyzer.Analyze(program);
                if (!analysisResult.IsValid)
                    return $"Semantic errors: {string.Join(", ", analysisResult.Errors.Select(e => e.Message))}";
            }

            var bytecodeResult = new BytecodeGenerator().Generate(ast);
            new VirtualMachine().Execute(bytecodeResult);

            return writer.ToString();
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}
