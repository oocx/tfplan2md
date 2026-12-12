using System;
using System.Collections.Immutable;
using System.Globalization;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Parses display-formatted Terraform attribute paths (dotted segments, <c>[n]</c> indices, and <c>["..."]</c> quoted
/// property keys) into <see cref="AttributePath"/> instances.
/// </summary>
internal static class AttributePathParser
{
    /// <summary>
    /// Parses a display-formatted attribute path into segments.
    /// </summary>
    /// <param name="text">The formatted path string.</param>
    /// <param name="path">The parsed path on success; otherwise <see cref="AttributePath.Empty"/>.</param>
    /// <returns><c>true</c> if the path syntax is valid and non-empty.</returns>
    internal static bool TryParseDisplay(string? text, out AttributePath path)
    {
        path = AttributePath.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var builder = ImmutableArray.CreateBuilder<AttributePathSegment>();
        var position = 0;

        while (position < text.Length)
        {
            if (text[position] == '.')
            {
                if (!TryReadPropertyAfterDot(text, ref position, builder))
                {
                    return false;
                }
            }
            else if (text[position] == '[')
            {
                if (!TryReadBracketSegment(text, ref position, builder))
                {
                    return false;
                }
            }
            else if (position == 0)
            {
                if (!TryReadBareProperty(text, ref position, builder))
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        if (builder.Count == 0)
        {
            return false;
        }

        path = new AttributePath(builder.ToImmutable());
        return true;
    }

    /// <summary>
    /// Reads a mandatory bare property name immediately following a separating dot.
    /// </summary>
    private static bool TryReadPropertyAfterDot(
        string text,
        ref int position,
        ImmutableArray<AttributePathSegment>.Builder builder)
    {
        if (position == 0)
        {
            return false;
        }

        position++;
        return TryReadBareProperty(text, ref position, builder);
    }

    /// <summary>
    /// Reads a bare property segment up to the next dot or bracket delimiter.
    /// </summary>
    private static bool TryReadBareProperty(
        string text,
        ref int position,
        ImmutableArray<AttributePathSegment>.Builder builder)
    {
        var start = position;
        while (position < text.Length && text[position] is not ('.' or '['))
        {
            if (text[position] is ']' or '"')
            {
                return false;
            }

            position++;
        }

        if (position == start)
        {
            return false;
        }

        var name = text[start..position];
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        builder.Add(AttributePathSegment.Property(name));
        return true;
    }

    /// <summary>
    /// Reads either a bracketed integer index (<c>[n]</c>) or a quoted property key (<c>["..."]</c>).
    /// </summary>
    private static bool TryReadBracketSegment(
        string text,
        ref int position,
        ImmutableArray<AttributePathSegment>.Builder builder)
    {
        position++;
        if (position >= text.Length)
        {
            return false;
        }

        if (text[position] == '"')
        {
            return TryReadQuotedKey(text, ref position, builder);
        }

        return TryReadIndex(text, ref position, builder);
    }

    /// <summary>
    /// Reads a quoted key segment starting at its opening quote character.
    /// </summary>
    private static bool TryReadQuotedKey(
        string text,
        ref int position,
        ImmutableArray<AttributePathSegment>.Builder builder)
    {
        position++;
        var start = position;
        while (position < text.Length && text[position] != '"')
        {
            position += text[position] == '\\' ? 2 : 1;
        }

        if (position + 1 >= text.Length || text[position] != '"' || text[position + 1] != ']')
        {
            return false;
        }

        var rawInsideQuotes = text[start..position];
        if (!TerraformKeyPath.TryUnescapeKey(rawInsideQuotes, out var key))
        {
            return false;
        }

        builder.Add(AttributePathSegment.Property(key));
        position += 2;
        return true;
    }

    /// <summary>
    /// Reads a non-negative integer array index up to its closing bracket.
    /// </summary>
    private static bool TryReadIndex(
        string text,
        ref int position,
        ImmutableArray<AttributePathSegment>.Builder builder)
    {
        var start = position;
        while (position < text.Length && char.IsDigit(text[position]))
        {
            position++;
        }

        if (position == start || position >= text.Length || text[position] != ']')
        {
            return false;
        }

        if (!int.TryParse(text.AsSpan(start, position - start), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            return false;
        }

        builder.Add(AttributePathSegment.ArrayIndex(index));
        position++;
        return true;
    }
}
