using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// The kind of one attribute path segment.
/// </summary>
internal enum DriftPathSegmentKind
{
    /// <summary>A bare attribute or map key name, for example <c>size</c>.</summary>
    Name,

    /// <summary>A numeric index, for example <c>[0]</c>.</summary>
    Index,

    /// <summary>A quoted element key, for example <c>["route-b"]</c>.</summary>
    Key,

    /// <summary>The <c>[*]</c> wildcard of an ignore rule.</summary>
    Wildcard
}

/// <summary>
/// One segment of an attribute path. Quoted keys keep their escaped text, so a rule and a row path written by
/// <see cref="Parsing.TerraformKeyPath.FormatKey"/> compare without unescaping.
/// </summary>
/// <param name="Kind">The segment kind.</param>
/// <param name="Text">The name, the index digits or the escaped key text between the quotes.</param>
internal readonly record struct DriftPathSegment(DriftPathSegmentKind Kind, string Text);

/// <summary>
/// Splits attribute paths, as drift entries display them, into segments. The same tokenizer reads ignore rules and
/// row paths, so both sides agree on what a segment is.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 4).
/// </summary>
internal static class DriftPathTokenizer
{
    /// <summary>
    /// Splits an attribute path into segments.
    /// </summary>
    /// <param name="path">The attribute path, for example <c>route["route-b"].address_prefix</c>.</param>
    /// <param name="allowWildcard">Whether <c>[*]</c> is accepted; only ignore rules use it.</param>
    /// <param name="segments">The segments when the path is well formed.</param>
    /// <returns><c>true</c> when the path is well formed.</returns>
    internal static bool TryTokenize(string path, bool allowWildcard, out IReadOnlyList<DriftPathSegment> segments)
    {
        var result = new List<DriftPathSegment>();
        segments = result;
        var position = 0;

        // A path starts with a name; later names follow a '.'; brackets follow a name or another bracket.
        if (!TryReadName(path, ref position, result))
        {
            return false;
        }

        while (position < path.Length)
        {
            var character = path[position];
            if (character == '.')
            {
                position++;
                if (!TryReadName(path, ref position, result))
                {
                    return false;
                }
            }
            else if (character == '[')
            {
                if (!TryReadBracket(path, ref position, allowWildcard, result))
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Reads a bare name up to the next '.' or '['. An empty name, a stray ']' or a quote outside brackets makes the
    /// path invalid.
    /// </summary>
    private static bool TryReadName(string path, ref int position, List<DriftPathSegment> result)
    {
        var start = position;
        while (position < path.Length && path[position] is not ('.' or '['))
        {
            if (path[position] is ']' or '"')
            {
                return false;
            }

            position++;
        }

        if (position == start)
        {
            return false;
        }

        result.Add(new DriftPathSegment(DriftPathSegmentKind.Name, path[start..position]));
        return true;
    }

    /// <summary>
    /// Reads a bracket segment starting at '[': an index, a quoted key with backslash escapes, or the wildcard.
    /// </summary>
    private static bool TryReadBracket(string path, ref int position, bool allowWildcard, List<DriftPathSegment> result)
    {
        position++;
        if (position >= path.Length)
        {
            return false;
        }

        if (path[position] == '"')
        {
            position++;
            var start = position;
            while (position < path.Length && path[position] != '"')
            {
                // An escape always takes the next character, so an escaped quote cannot end the key.
                position += path[position] == '\\' ? 2 : 1;
            }

            if (position >= path.Length || position + 1 >= path.Length || path[position + 1] != ']')
            {
                return false;
            }

            result.Add(new DriftPathSegment(DriftPathSegmentKind.Key, path[start..position]));
            position += 2;
            return true;
        }

        var contentStart = position;
        var offset = path.AsSpan(position).IndexOf(']');
        if (offset < 0)
        {
            return false;
        }

        var close = position + offset;

        var content = path[contentStart..close];
        position = close + 1;
        if (allowWildcard && content == "*")
        {
            result.Add(new DriftPathSegment(DriftPathSegmentKind.Wildcard, content));
            return true;
        }

        if (content.Length == 0 || !content.All(char.IsAsciiDigit))
        {
            return false;
        }

        result.Add(new DriftPathSegment(DriftPathSegmentKind.Index, content));
        return true;
    }
}
