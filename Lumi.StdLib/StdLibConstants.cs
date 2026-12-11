namespace Lumi.StdLib;

public static class StdLibConstants
{
    public static class ArrayMethods
    {
        public const string Add = "add";
        public const string Remove = "remove";
        public const string RemoveAt = "removeAt";
        public const string Length = "length";
        public const string Contains = "contains";
        public const string IndexOf = "indexOf";
        public const string Sort = "sort";
        public const string Reverse = "reverse";
        public const string Join = "join";
        public const string Sum = "sum";
        public const string Min = "min";
        public const string Max = "max";
    }

    public static class StringMethods
    {
        public const string Length = "length";
        public const string ToInt = "toInt";
        public const string Trim = "trim";
        public const string Split = "split";
        public const string Chars = "chars";
        public const string IndexOf = "indexOf";
        public const string Contains = "contains";
        public const string Substring = "substring";
        public const string StartsWith = "startsWith";
        public const string EndsWith = "endsWith";
        public const string Replace = "replace";
    }

    public static class MapMethods
    {
        public const string Get = "get";
        public const string GetOr = "getOr";
        public const string Set = "set";
        public const string Has = "has";
        public const string Remove = "remove";
        public const string Keys = "keys";
        public const string Values = "values";
        public const string Length = "length";
    }

    public static class SetMethods
    {
        public const string Add = "add";
        public const string Has = "has";
        public const string Contains = "contains";
        public const string Remove = "remove";
        public const string Length = "length";
        public const string Values = "values";
    }

    public static class TupleMethods
    {
        public const string Length = "length";
    }

    public static class FilePreludeMethods
    {
        public const string Create = "create";
        public const string Delete = "delete";
        public const string ReadText = "readText";
        public const string WriteText = "writeText";
        public const string AppendText = "appendText";
        public const string ReadLines = "readLines";
        public const string WriteLines = "writeLines";
    }

    public static class MapPreludeMethods
    {
        public const string Create = "create";
    }

    public static class AssertPreludeMethods
    {
        public const string Equal = "equal";
        public const string IsTrue = "isTrue";
    }

    public static class ClockPreludeMethods
    {
        public const string Now = "now";
    }

    public static class ScriptPreludeMethods
    {
        public const string Args = "args";
    }

    public static class SetPreludeMethods
    {
        public const string Create = "create";
        public const string From = "from";
    }

    public static class MathPreludeMethods
    {
        public const string Abs = "abs";
        public const string Min = "min";
        public const string Max = "max";
        public const string Floor = "floor";
        public const string Ceil = "ceil";
        public const string Sqrt = "sqrt";
        public const string Pow = "pow";
    }
}
