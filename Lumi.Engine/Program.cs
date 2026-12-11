using Lumi.Bytecode;
using Lumi.Engine;
using Lumi.VM;
using Microsoft.Extensions.DependencyInjection;
using SemanticAnalyzerType = Lumi.SemanticAnalyzer.SemanticAnalyzer;

var serviceProvider = new ServiceCollection()
    .AddLumiEngine()
    .BuildServiceProvider();

#if DEBUG
var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
Directory.SetCurrentDirectory(repoRoot);
#endif

// `Lumi.Engine <script> [args...]` runs one script and exits; the extra words are available as Script.args().
if (args.Length > 0)
{
    var source = await LoadScript(args[0]);
    if (string.IsNullOrEmpty(source))
    {
        return 1;
    }

    return ExecuteScript(source, args[1..], serviceProvider, clearConsole: false) ? 0 : 1;
}

while (true)
{
    Console.WriteLine("Execute S or R? (script/repl)");
    var choice = Console.ReadLine()?.ToLower().Trim();

    switch (choice)
    {
        case "s":
            Console.WriteLine("Enter script name (no extension), optionally followed by arguments: ");
            var words = (Console.ReadLine() ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (words.Length == 0)
            {
                break;
            }

            ExecuteScript(await LoadScript(words[0]), words[1..], serviceProvider, clearConsole: true);
            break;

        case "r":
            Console.WriteLine("Entering REPL mode. Type your code below:");
            Repl(serviceProvider);
            break;
    }
}

// Finds a script by name under Examples: a path to an existing file wins, then an exact file name
// (so "day01" picks day01.lumi over day01_part2.lumi), then the first file whose path contains the name.
static async Task<string> LoadScript(string scriptName)
{
    var path = File.Exists(scriptName) ? scriptName : FindExampleScript(scriptName);

    if (string.IsNullOrEmpty(path) || !File.Exists(path))
    {
        Console.Error.WriteLine($"Script not found: {scriptName}");
        return string.Empty;
    }

    return await File.ReadAllTextAsync(path);
}

static string FindExampleScript(string scriptName)
{
    var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Examples"));
    if (!Directory.Exists(root))
    {
        return string.Empty;
    }

    var files = Directory.GetFiles(root, "*.lumi", SearchOption.AllDirectories);
    return files.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), scriptName, StringComparison.OrdinalIgnoreCase))
        ?? files.FirstOrDefault(f => f.Contains(scriptName, StringComparison.OrdinalIgnoreCase))
        ?? string.Empty;
}

static bool ExecuteScript(string source, string[] scriptArguments, IServiceProvider serviceProvider, bool clearConsole)
{
    if (string.IsNullOrEmpty(source))
    {
        return false;
    }

    var vm = new VirtualMachine { ScriptArguments = scriptArguments };
    var bytecodeGenerator = new BytecodeGenerator();
    var semanticAnalyzer = new SemanticAnalyzerType();

    if (clearConsole)
    {
        Console.Clear();
        Console.WriteLine("Result: ");
    }

    try
    {
        var pipeline = serviceProvider.GetRequiredService<ExecutionPipeline>();
        return pipeline.TryExecute(source, vm, bytecodeGenerator, semanticAnalyzer, Console.Out);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return false;
    }
}

static void Repl(IServiceProvider serviceProvider)
{
    var vm = new VirtualMachine();
    var bytecodeGenerator = new BytecodeGenerator();
    var semanticAnalyzer = new SemanticAnalyzerType();

    while (true)
    {
        Console.Write("> ");
        var source = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(source))
        {
            continue;
        }

        try
        {
            var pipeline = serviceProvider.GetRequiredService<ExecutionPipeline>();
            pipeline.TryExecute(source, vm, bytecodeGenerator, semanticAnalyzer, Console.Out);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.ToString());
        }
    }
}