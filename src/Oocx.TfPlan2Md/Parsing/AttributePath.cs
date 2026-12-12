using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Identifies the structural role of one segment within an <see cref="AttributePath"/>.
/// </summary>
internal enum AttributePathSegmentKind
{
    /// <summary>An object property or map entry name.</summary>
    Property,

    /// <summary>A zero-based numeric array element index.</summary>
    Index,

    /// <summary>A name-keyed list element identifier (<c>["name"]</c>).</summary>
    NamedElement
}

/// <summary>
/// Represents one structural segment in a Terraform attribute path.
/// </summary>
/// <param name="Kind">The structural kind of segment.</param>
/// <param name="Name">The raw unescaped property or element name, or <c>null</c> for index segments.</param>
/// <param name="Index">The zero-based index for <see cref="AttributePathSegmentKind.Index"/>, or <c>-1</c>.</param>
internal readonly record struct AttributePathSegment(AttributePathSegmentKind Kind, string? Name, int Index)
{
    /// <summary>
    /// Creates an object property or map key segment.
    /// </summary>
    /// <param name="name">The raw unescaped property or key name.</param>
    /// <returns>A property segment.</returns>
    internal static AttributePathSegment Property(string name)
        => new(AttributePathSegmentKind.Property, name, -1);

    /// <summary>
    /// Creates a numeric array index segment.
    /// </summary>
    /// <param name="index">The zero-based array index.</param>
    /// <returns>An index segment.</returns>
    internal static AttributePathSegment ArrayIndex(int index)
        => new(AttributePathSegmentKind.Index, null, index);

    /// <summary>
    /// Creates a name-matched list element segment.
    /// </summary>
    /// <param name="name">The raw element name.</param>
    /// <returns>A named-element segment.</returns>
    internal static AttributePathSegment Named(string name)
        => new(AttributePathSegmentKind.NamedElement, name, -1);
}

/// <summary>
/// Immutable structural representation of a Terraform attribute path that distinguishes nested properties, literal map
/// keys, numeric array indices, and name-matched element keys without string delimiter collisions.
/// Related issue: docs/issues/169-runtime-review-fixes/analysis.md.
/// </summary>
internal sealed class AttributePath : IEquatable<AttributePath>
{
    /// <summary>Precomputed hash code covering all segments.</summary>
    private readonly int _hashCode;

    /// <summary>Cached display representation.</summary>
    private string? _display;

    /// <summary>
    /// Gets the empty root attribute path.
    /// </summary>
    internal static AttributePath Empty { get; } = new([]);

    /// <summary>
    /// Initializes a new instance of the <see cref="AttributePath"/> class.
    /// </summary>
    /// <param name="segments">The ordered structural path segments.</param>
    internal AttributePath(ImmutableArray<AttributePathSegment> segments)
    {
        Segments = segments.IsDefault ? [] : segments;
        var hash = 17;
        foreach (var segment in Segments)
        {
            hash = HashCode.Combine(hash, segment);
        }

        _hashCode = hash;
    }

    /// <summary>
    /// Gets the ordered segments making up this path.
    /// </summary>
    internal ImmutableArray<AttributePathSegment> Segments { get; }

    /// <summary>
    /// Gets a value indicating whether this path is the root path (no segments).
    /// </summary>
    internal bool IsEmpty => Segments.IsEmpty;

    /// <summary>
    /// Gets the top-level property name when the path starts with a property segment; otherwise <see cref="string.Empty"/>.
    /// </summary>
    internal string TopLevelAttributeName
        => !Segments.IsEmpty && Segments[0].Kind == AttributePathSegmentKind.Property
            ? Segments[0].Name!
            : string.Empty;

    /// <summary>
    /// Returns a new path with an appended object property or literal map key segment.
    /// </summary>
    /// <param name="name">The raw unescaped property or map key name.</param>
    /// <returns>A new <see cref="AttributePath"/>.</returns>
    internal AttributePath AppendProperty(string name)
        => new(Segments.Add(AttributePathSegment.Property(name)));

    /// <summary>
    /// Returns a new path with an appended array index segment.
    /// </summary>
    /// <param name="index">The zero-based element index.</param>
    /// <returns>A new <see cref="AttributePath"/>.</returns>
    internal AttributePath AppendIndex(int index)
        => new(Segments.Add(AttributePathSegment.ArrayIndex(index)));

    /// <summary>
    /// Returns a new path with an appended name-matched element segment.
    /// </summary>
    /// <param name="name">The raw element name.</param>
    /// <returns>A new <see cref="AttributePath"/>.</returns>
    internal AttributePath AppendNamedElement(string name)
        => new(Segments.Add(AttributePathSegment.Named(name)));

    /// <summary>
    /// Returns a new path formed by appending all segments of <paramref name="suffix"/>.
    /// </summary>
    /// <param name="suffix">The trailing path segments to append.</param>
    /// <returns>The combined <see cref="AttributePath"/>.</returns>
    internal AttributePath Append(AttributePath suffix)
        => suffix.IsEmpty ? this : new(Segments.AddRange(suffix.Segments));

    /// <summary>
    /// Determines whether this path begins with all segments of <paramref name="prefix"/>.
    /// </summary>
    /// <param name="prefix">The candidate prefix path.</param>
    /// <returns><c>true</c> if <paramref name="prefix"/> matches the leading segments of this path.</returns>
    internal bool StartsWith(AttributePath prefix)
    {
        if (prefix.Segments.Length > Segments.Length)
        {
            return false;
        }

        return Segments.AsSpan(0, prefix.Segments.Length).SequenceEqual(prefix.Segments.AsSpan());
    }

    /// <summary>
    /// Returns the suffix of this path after stripping <paramref name="prefix"/>.
    /// </summary>
    /// <param name="prefix">The prefix to strip.</param>
    /// <returns>The relative suffix path, or <c>this</c> when <paramref name="prefix"/> does not match.</returns>
    internal AttributePath RelativeTo(AttributePath prefix)
    {
        if (!StartsWith(prefix))
        {
            return this;
        }

        var remaining = Segments.Length - prefix.Segments.Length;
        return remaining == 0 ? Empty : new(ImmutableArray.Create(Segments, prefix.Segments.Length, remaining));
    }

    /// <summary>
    /// Enumerates this path followed by every non-empty ancestor prefix from most specific to top level.
    /// </summary>
    /// <returns>Every prefix path down to length 1.</returns>
    internal IEnumerable<AttributePath> GetAncestors()
    {
        for (var length = Segments.Length; length >= 1; length--)
        {
            yield return length == Segments.Length
                ? this
                : new AttributePath(ImmutableArray.Create(Segments, 0, length));
        }
    }

    /// <summary>
    /// Formats the path for report display, quoting literal property keys only when they contain path delimiters,
    /// quotes, backslashes, whitespace, or control characters (or are empty).
    /// </summary>
    /// <returns>The formatted display path.</returns>
    internal string FormatDisplay() => _display ??= BuildDisplay();

    /// <summary>
    /// Parses a display-formatted attribute path into a structured <see cref="AttributePath"/>.
    /// </summary>
    /// <param name="text">The display path string.</param>
    /// <param name="path">The parsed path when valid.</param>
    /// <returns><c>true</c> when parsing succeeded.</returns>
    internal static bool TryParseDisplay(string? text, out AttributePath path)
        => AttributePathParser.TryParseDisplay(text, out path);

    /// <inheritdoc />
    public bool Equals(AttributePath? other)
        => ReferenceEquals(this, other)
            || (other is not null && Segments.AsSpan().SequenceEqual(other.Segments.AsSpan()));

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is AttributePath other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _hashCode;

    /// <summary>
    /// Compares all segments structurally against <paramref name="other"/> for deterministic ordering tie-breaking.
    /// </summary>
    /// <param name="other">The other path to compare against.</param>
    /// <returns>Negative if less than <paramref name="other"/>, zero if equal, or positive if greater.</returns>
    internal int CompareSegmentsTo(AttributePath? other)
    {
        if (other is null)
        {
            return 1;
        }

        var count = Math.Min(Segments.Length, other.Segments.Length);
        for (var index = 0; index < count; index++)
        {
            var cmp = CompareSegments(Segments[index], other.Segments[index]);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return Segments.Length.CompareTo(other.Segments.Length);
    }

    /// <inheritdoc />
    public override string ToString() => FormatDisplay();

    /// <summary>
    /// Formats every segment cleanly for user-facing tables and summaries.
    /// </summary>
    private string BuildDisplay()
    {
        if (Segments.IsEmpty)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var segment in Segments)
        {
            switch (segment.Kind)
            {
                case AttributePathSegmentKind.Property when NeedsQuoting(segment.Name!):
                    builder.Append(TerraformKeyPath.FormatKey(segment.Name!));
                    break;
                case AttributePathSegmentKind.Property:
                    if (builder.Length > 0)
                    {
                        builder.Append('.');
                    }

                    builder.Append(segment.Name);
                    break;
                case AttributePathSegmentKind.Index:
                    builder.Append(CultureInfo.InvariantCulture, $"[{segment.Index}]");
                    break;
                case AttributePathSegmentKind.NamedElement:
                    builder.Append(TerraformKeyPath.FormatKey(segment.Name!));
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Determines whether a literal property name must be formatted as <c>["..."]</c> to avoid colliding with nested
    /// property or array index notation.
    /// </summary>
    /// <param name="name">The property or map key name.</param>
    /// <returns><c>true</c> when bracket-quoting is required.</returns>
    private static bool NeedsQuoting(string name)
    {
        return name.Length == 0 || name.Any(character =>
            character is '.' or '[' or ']' or '"' or '\\'
            || char.IsWhiteSpace(character)
            || char.IsControl(character));
    }

    /// <summary>
    /// Compares two path segments deterministically for total ordering tie-breaking.
    /// </summary>
    private static int CompareSegments(AttributePathSegment left, AttributePathSegment right)
    {
        var kindCmp = left.Kind.CompareTo(right.Kind);
        if (kindCmp != 0)
        {
            return kindCmp;
        }

        return left.Kind == AttributePathSegmentKind.Index
            ? left.Index.CompareTo(right.Index)
            : string.CompareOrdinal(left.Name, right.Name);
    }
}
