using System.Buffers;
using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Tracks the position inside a JSON document that error messages name, for example
/// <c>$.resource_changes[0].address</c>.
/// </summary>
/// <remarks>
/// The text equals the one the framework's JSON serializer gave, because users see it and search for it.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Path rules).
/// </remarks>
internal sealed class JsonBindingPath
{
    /// <summary>Characters that make the serializer write a name in brackets and quotes.</summary>
    private static readonly SearchValues<char> SpecialCharacters = SearchValues.Create(". '/\"[]()\t\n\r\f\b\\\u0085\u2028\u2029$");

    /// <summary>The innermost open object, map or array, or <c>null</c> at the root.</summary>
    private Frame? _current;

    /// <summary>Opens an object or a map. It adds nothing to the path until a name is set.</summary>
    internal void EnterObject() => _current = new Frame(_current, index: -1);

    /// <summary>Opens an array whose first element is read next.</summary>
    internal void EnterArray() => _current = new Frame(_current, index: 0);

    /// <summary>
    /// Closes the innermost object, map or array. The outermost one stays, because the serializer names the last key of a
    /// map in the error for text after the document.
    /// </summary>
    internal void Leave() => _current = _current!.Parent ?? _current;

    /// <summary>
    /// Sets the name whose value is read next.
    /// </summary>
    /// <param name="name">The unescaped name as written in the document, or <c>null</c> when no value is being read.</param>
    internal void SetName(string? name) => _current!.Name = name;

    /// <summary>Records that an array element is complete.</summary>
    internal void CompleteElement() => _current!.Index++;

    /// <summary>
    /// Builds the path text.
    /// </summary>
    /// <returns>The path, which starts with <c>$</c>.</returns>
    public override string ToString()
    {
        var path = new StringBuilder("$");
        Append(path, _current);
        return path.ToString();
    }

    /// <summary>Appends a frame after the frames around it.</summary>
    /// <param name="path">The path text.</param>
    /// <param name="frame">The frame, or <c>null</c> for the root.</param>
    private static void Append(StringBuilder path, Frame? frame)
    {
        if (frame is null)
        {
            return;
        }

        Append(path, frame.Parent);
        if (frame.Index >= 0)
        {
            path.Append('[').Append(frame.Index.ToString(CultureInfo.InvariantCulture)).Append(']');
        }
        else if (frame.Name is { } name)
        {
            AppendName(path, name);
        }
    }

    /// <summary>Appends a name, quoted when it contains a special character.</summary>
    /// <param name="path">The path text.</param>
    /// <param name="name">The name.</param>
    private static void AppendName(StringBuilder path, string name)
    {
        if (name.AsSpan().IndexOfAny(SpecialCharacters) < 0)
        {
            path.Append('.').Append(name);
            return;
        }

        path.Append("['")
            .Append(name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal))
            .Append("']");
    }

    /// <summary>One open object, map or array.</summary>
    /// <param name="parent">The frame around this one.</param>
    /// <param name="index">The index of the element that is read next, or -1 for an object or map.</param>
    private sealed class Frame(Frame? parent, int index)
    {
        /// <summary>Gets the frame around this one.</summary>
        internal Frame? Parent { get; } = parent;

        /// <summary>Gets or sets the number of completed elements, or -1 for an object or map.</summary>
        internal int Index { get; set; } = index;

        /// <summary>Gets or sets the name whose value is being read.</summary>
        internal string? Name { get; set; }
    }
}
