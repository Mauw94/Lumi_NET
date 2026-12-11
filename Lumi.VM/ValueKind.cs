namespace Lumi.VM;

/// <summary>
/// All the different ValueKinds.
/// </summary>
internal enum ValueKind
{
    Number,
    String,
    Boolean,
    Array,
    Map,
    Struct,
    NativeObject,
    Function,
    Null,
    Undefined,
    HeapObject,
    Reference,
    Set,
    Tuple
}