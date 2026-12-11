namespace Lumi.StdLib;

/// <summary>
/// Provides a registry of standard library globals and methods, allowing lookup by name. 
/// This includes prelude globals (like "File") and their associated methods, as well as array methods. 
/// The registry is used by the VM to resolve method calls on native objects and arrays at runtime.
/// NOTE: 
/// Prelude methods are called on a global name that's always available without import. (File.readLines(), Map.create(), Set.from(),..).
/// Value methods are called on a value you hold (x.sort(), line.split(","), seen.has(p),..).
/// </summary>
public static class StandardLibraryRegistry
{
    public const string FilePreludeName = "File";
    public const string MapPreludeName = "Map";
    public const string MathPreludeName = "Math";
    public const string SetPreludeName = "Set";
    public const string AssertPreludeName = "Assert";
    public const string ClockPreludeName = "Clock";
    public const string ScriptPreludeName = "Script";

    /// <summary>
    /// Set of globals automatically available in the standard library by default (no import needed), keyed by their name. 
    /// Each global has an associated descriptor that includes its name and type information.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, PreludeGlobalDescriptor> PreludeGlobalsByName
        = new Dictionary<string, PreludeGlobalDescriptor>(StringComparer.Ordinal)
        {
            [FilePreludeName] = new(FilePreludeName, StdLibTypeDescriptor.NativeObject(FilePreludeName)),
            [MapPreludeName] = new(MapPreludeName, StdLibTypeDescriptor.NativeObject(MapPreludeName)),
            [MathPreludeName] = new(MathPreludeName, StdLibTypeDescriptor.NativeObject(MathPreludeName)),
            [SetPreludeName] = new(SetPreludeName, StdLibTypeDescriptor.NativeObject(SetPreludeName)),
            [AssertPreludeName] = new(AssertPreludeName, StdLibTypeDescriptor.NativeObject(AssertPreludeName)),
            [ClockPreludeName] = new(ClockPreludeName, StdLibTypeDescriptor.NativeObject(ClockPreludeName)),
            [ScriptPreludeName] = new(ScriptPreludeName, StdLibTypeDescriptor.NativeObject(ScriptPreludeName)),
        };

    // NOTE: will this be available in the prelude or do we want an import for this?
    // NOTE: type descriptors for array methods are a bit tricky since they depend on the type of the array elements, which is not known at compile time.
    // For simplicity, we can use a placeholder type descriptor (e.g. "Unknown") for the element type in the method signatures,
    // and the VM can handle the actual types at runtime.

    /// <summary>
    /// Provides a mapping of standard array method names to their corresponding type descriptors for use in the
    /// standard library.
    /// </summary>
    /// <remarks><see cref="Dictionary{TKey, TValue}"/>Dictionary&lt;string, StdLibMethodDescriptor&gt; 
    /// TKey: Method name (e.g. "add", "remove", "length", "contains")
    /// TValue: StdLibMethodDescriptor containing parameter types and return type for the method.
    /// </remarks>
    private static readonly Dictionary<string, StdLibMethodDescriptor> ArrayMethods
        = new(StringComparer.Ordinal)
        {
            [StdLibConstants.ArrayMethods.Add] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Array()),
            [StdLibConstants.ArrayMethods.Remove] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.ArrayMethods.Length] = new([], StdLibTypeDescriptor.Int()),
            [StdLibConstants.ArrayMethods.Contains] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.ArrayMethods.RemoveAt] = new([StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Unknown()),
            [StdLibConstants.ArrayMethods.IndexOf] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Int()),
            [StdLibConstants.ArrayMethods.Sort] = new([], StdLibTypeDescriptor.Array()),
            [StdLibConstants.ArrayMethods.Reverse] = new([], StdLibTypeDescriptor.Array()),
            [StdLibConstants.ArrayMethods.Join] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.String()),
            [StdLibConstants.ArrayMethods.Sum] = new([], StdLibTypeDescriptor.Int()),
            [StdLibConstants.ArrayMethods.Min] = new([], StdLibTypeDescriptor.Unknown()),
            [StdLibConstants.ArrayMethods.Max] = new([], StdLibTypeDescriptor.Unknown()),
        };

    /// <summary>
    /// Methods available on string values, e.g. <c>line.split(",")</c>.
    /// </summary>
    private static readonly Dictionary<string, StdLibMethodDescriptor> StringMethods
        = new(StringComparer.Ordinal)
        {
            [StdLibConstants.StringMethods.Length] = new([], StdLibTypeDescriptor.Int()),
            [StdLibConstants.StringMethods.ToInt] = new([], StdLibTypeDescriptor.Int()),
            [StdLibConstants.StringMethods.Trim] = new([], StdLibTypeDescriptor.String()),
            [StdLibConstants.StringMethods.Split] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Array()),
            [StdLibConstants.StringMethods.Chars] = new([], StdLibTypeDescriptor.Array()),
            [StdLibConstants.StringMethods.IndexOf] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Int()),
            [StdLibConstants.StringMethods.Contains] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.StringMethods.Substring] = new([StdLibTypeDescriptor.Int(), StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.String()),
            [StdLibConstants.StringMethods.StartsWith] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.StringMethods.EndsWith] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.StringMethods.Replace] = new([StdLibTypeDescriptor.String(), StdLibTypeDescriptor.String()], StdLibTypeDescriptor.String()),
        };

    /// <summary>
    /// Methods available on map values created with <c>Map.create()</c>.
    /// </summary>
    private static readonly Dictionary<string, StdLibMethodDescriptor> MapMethods
        = new(StringComparer.Ordinal)
        {
            [StdLibConstants.MapMethods.Get] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Unknown()),
            [StdLibConstants.MapMethods.GetOr] = new([StdLibTypeDescriptor.Unknown(), StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Unknown()),
            [StdLibConstants.MapMethods.Set] = new([StdLibTypeDescriptor.Unknown(), StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Map()),
            [StdLibConstants.MapMethods.Has] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.MapMethods.Remove] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.MapMethods.Keys] = new([], StdLibTypeDescriptor.Array()),
            [StdLibConstants.MapMethods.Values] = new([], StdLibTypeDescriptor.Array()),
            [StdLibConstants.MapMethods.Length] = new([], StdLibTypeDescriptor.Int()),
        };

    /// <summary>
    /// Methods available on set values created with <c>Set.create()</c> or <c>Set.from(list)</c>.
    /// </summary>
    private static readonly Dictionary<string, StdLibMethodDescriptor> SetMethods
        = new(StringComparer.Ordinal)
        {
            [StdLibConstants.SetMethods.Add] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Set()),
            [StdLibConstants.SetMethods.Has] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.SetMethods.Contains] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.SetMethods.Remove] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Boolean()),
            [StdLibConstants.SetMethods.Length] = new([], StdLibTypeDescriptor.Int()),
            [StdLibConstants.SetMethods.Values] = new([], StdLibTypeDescriptor.Array()),
        };

    /// <summary>
    /// Methods available on tuples such as <c>(row, col)</c>.
    /// </summary>
    private static readonly Dictionary<string, StdLibMethodDescriptor> TupleMethods
        = new(StringComparer.Ordinal)
        {
            [StdLibConstants.TupleMethods.Length] = new([], StdLibTypeDescriptor.Int()),
        };

    /// <summary>
    /// Provides a mapping of prelude names to their corresponding standard library method descriptors.
    /// </summary>
    /// <remarks><see cref="Dictionary{TKey, TValue}"/>
    /// TKey: Prelude name 
    /// TValue: Dictionary of method names to descriptors.
    /// Descriptors: list of parameter types and return type for each method.</remarks>
    private static readonly Dictionary<string, IReadOnlyDictionary<string, StdLibMethodDescriptor>> PreludeMethods
        = new(StringComparer.Ordinal)
        {
            [FilePreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.FilePreludeMethods.ReadText] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.String()),
                [StdLibConstants.FilePreludeMethods.WriteText] = new([StdLibTypeDescriptor.String(), StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Undefined()),
                [StdLibConstants.FilePreludeMethods.AppendText] = new([StdLibTypeDescriptor.String(), StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Undefined()),
                [StdLibConstants.FilePreludeMethods.ReadLines] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Array()),
                [StdLibConstants.FilePreludeMethods.WriteLines] = new([StdLibTypeDescriptor.String(), StdLibTypeDescriptor.Array()], StdLibTypeDescriptor.Undefined()),
                [StdLibConstants.FilePreludeMethods.Create] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Undefined()),
                [StdLibConstants.FilePreludeMethods.Delete] = new([StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Undefined()),
            },
            [MapPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.MapPreludeMethods.Create] = new([], StdLibTypeDescriptor.Map()),
            },
            [AssertPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.AssertPreludeMethods.Equal] = new([StdLibTypeDescriptor.Unknown(), StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Undefined()),
                [StdLibConstants.AssertPreludeMethods.IsTrue] = new([StdLibTypeDescriptor.Boolean(), StdLibTypeDescriptor.String()], StdLibTypeDescriptor.Undefined()),
            },
            [ClockPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.ClockPreludeMethods.Now] = new([], StdLibTypeDescriptor.Int()),
            },
            [ScriptPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.ScriptPreludeMethods.Args] = new([], StdLibTypeDescriptor.Array()),
            },
            [SetPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.SetPreludeMethods.Create] = new([], StdLibTypeDescriptor.Set()),
                [StdLibConstants.SetPreludeMethods.From] = new([StdLibTypeDescriptor.Unknown()], StdLibTypeDescriptor.Set()),
            },
            [MathPreludeName] = new Dictionary<string, StdLibMethodDescriptor>(StringComparer.Ordinal)
            {
                [StdLibConstants.MathPreludeMethods.Abs] = new([StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Min] = new([StdLibTypeDescriptor.Int(), StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Max] = new([StdLibTypeDescriptor.Int(), StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Floor] = new([StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Ceil] = new([StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Sqrt] = new([StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
                [StdLibConstants.MathPreludeMethods.Pow] = new([StdLibTypeDescriptor.Int(), StdLibTypeDescriptor.Int()], StdLibTypeDescriptor.Int()),
            },
        };

    public static IReadOnlyCollection<PreludeGlobalDescriptor> PreludeGlobals => [.. PreludeGlobalsByName.Values];

    public static bool TryGetPreludeGlobal(string name, out PreludeGlobalDescriptor? descriptor)
        => PreludeGlobalsByName.TryGetValue(name, out descriptor);

    public static bool TryGetArrayMethod(string methodName, out StdLibMethodDescriptor? descriptor)
        => ArrayMethods.TryGetValue(methodName, out descriptor);

    public static bool TryGetStringMethod(string methodName, out StdLibMethodDescriptor? descriptor)
        => StringMethods.TryGetValue(methodName, out descriptor);

    public static bool TryGetMapMethod(string methodName, out StdLibMethodDescriptor? descriptor)
        => MapMethods.TryGetValue(methodName, out descriptor);

    public static bool TryGetSetMethod(string methodName, out StdLibMethodDescriptor? descriptor)
        => SetMethods.TryGetValue(methodName, out descriptor);

    public static bool TryGetTupleMethod(string methodName, out StdLibMethodDescriptor? descriptor)
        => TupleMethods.TryGetValue(methodName, out descriptor);

    public static bool TryGetPreludeMethod(string preludeName, string methodName, out StdLibMethodDescriptor? descriptor)
    {
        descriptor = null;

        return PreludeMethods.TryGetValue(preludeName, out var methods) && methods.TryGetValue(methodName, out descriptor);
    }
}
