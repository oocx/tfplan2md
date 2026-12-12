namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Type names for error messages about values with the wrong type.
/// </summary>
/// <remarks>
/// The messages contain the names that <c>Type.ToString()</c> gives. They are constants because trimming may remove the
/// name of a type from the published application.
/// </remarks>
internal static class JsonTypeNames
{
    /// <summary>The namespace of the plan records.</summary>
    internal const string Namespace = "Oocx.TfPlan2Md.Parsing.";

    /// <summary>The name of the list type without its element type.</summary>
    internal const string List = "System.Collections.Generic.IReadOnlyList`1";

    /// <summary>The name of the map type without its key and value types.</summary>
    internal const string Map = "System.Collections.Generic.IReadOnlyDictionary`2";

    /// <summary>The name of the text type.</summary>
    internal const string StringType = "System.String";

    /// <summary>The name of the type for values of any kind.</summary>
    internal const string ElementType = "System.Text.Json.JsonElement";
}
