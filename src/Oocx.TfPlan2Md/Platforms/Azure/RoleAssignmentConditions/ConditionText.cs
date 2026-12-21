using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// The kind of a part of a <see cref="ConditionText"/>.
/// </summary>
internal enum ConditionPartKind
{
    /// <summary>Fixed wording of the section, written as it is.</summary>
    Literal,

    /// <summary>Text from the plan or a lookup (a role or principal name), which each format escapes.</summary>
    Text,

    /// <summary>A code span: an action name, or an ID no lookup resolved.</summary>
    Code,
}

/// <summary>
/// One part of a <see cref="ConditionText"/>.
/// </summary>
/// <param name="Kind">The kind of the part.</param>
/// <param name="Value">The unescaped value.</param>
internal readonly record struct ConditionPart(ConditionPartKind Kind, string Value);

/// <summary>
/// Format-neutral text of the condition section (a warning, a change, a table cell): parts that each format writes in
/// its own way, so markdown keeps its escaping and code spans and HTML writes encoded text and <c>code</c> elements.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 neutral view models).
/// </remarks>
internal sealed class ConditionText
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConditionText"/> class.
    /// </summary>
    /// <param name="parts">The parts.</param>
    private ConditionText(IReadOnlyList<ConditionPart> parts)
    {
        Parts = parts;
    }

    /// <summary>Gets the empty text.</summary>
    internal static ConditionText Empty { get; } = new([]);

    /// <summary>Gets the parts in order.</summary>
    internal IReadOnlyList<ConditionPart> Parts { get; }

    /// <summary>
    /// Concatenates two texts.
    /// </summary>
    /// <param name="left">The first text.</param>
    /// <param name="right">The second text.</param>
    /// <returns>The concatenation.</returns>
    public static ConditionText operator +(ConditionText left, ConditionText right) => new([.. left.Parts, .. right.Parts]);

    /// <summary>
    /// Appends fixed wording to a text.
    /// </summary>
    /// <param name="left">The text.</param>
    /// <param name="right">The wording.</param>
    /// <returns>The concatenation.</returns>
    public static ConditionText operator +(ConditionText left, string right) => left + Literal(right);

    /// <summary>
    /// Prepends fixed wording to a text.
    /// </summary>
    /// <param name="left">The wording.</param>
    /// <param name="right">The text.</param>
    /// <returns>The concatenation.</returns>
    public static ConditionText operator +(string left, ConditionText right) => Literal(left) + right;

    /// <summary>
    /// Returns fixed wording.
    /// </summary>
    /// <param name="value">The wording.</param>
    /// <returns>The text.</returns>
    internal static ConditionText Literal(string value) => Of(ConditionPartKind.Literal, value);

    /// <summary>
    /// Returns text from the plan or a lookup, which each format escapes.
    /// </summary>
    /// <param name="value">The unescaped text.</param>
    /// <returns>A one-part text.</returns>
    internal static ConditionText Text(string value) => Of(ConditionPartKind.Text, value);

    /// <summary>
    /// Returns a code span.
    /// </summary>
    /// <param name="value">The code.</param>
    /// <returns>The text.</returns>
    internal static ConditionText Code(string value) => Of(ConditionPartKind.Code, value);

    /// <summary>
    /// Joins texts with fixed wording between them.
    /// </summary>
    /// <param name="separator">The wording between two texts.</param>
    /// <param name="texts">The texts.</param>
    /// <returns>The joined text.</returns>
    internal static ConditionText Join(string separator, IEnumerable<ConditionText> texts)
    {
        var parts = new List<ConditionPart>();
        foreach (var text in texts)
        {
            if (parts.Count > 0 && separator.Length > 0)
            {
                parts.Add(new ConditionPart(ConditionPartKind.Literal, separator));
            }

            parts.AddRange(text.Parts);
        }

        return new ConditionText(parts);
    }

    /// <summary>
    /// Returns the unescaped text of all parts, for search and tests.
    /// </summary>
    /// <returns>The plain text.</returns>
    public override string ToString() => string.Concat(Parts.Select(part => part.Value));

    /// <summary>
    /// Returns a one-part text, or the empty text for an empty value.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    private static ConditionText Of(ConditionPartKind kind, string value)
        => value.Length == 0 ? Empty : new([new ConditionPart(kind, value)]);
}
