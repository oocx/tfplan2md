using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// The three things a delegation clause can constrain.
/// </summary>
internal enum ConstraintDimension
{
    /// <summary>Role definition IDs.</summary>
    Roles,

    /// <summary>Principal types.</summary>
    PrincipalTypes,

    /// <summary>Principal object IDs.</summary>
    Principals,
}

/// <summary>
/// Formats constraint values as escaped markdown. The summary table, the warnings and the change
/// list all use it, so a value reads the same everywhere in the section (spec D4, W1, C2).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
internal static class ConditionCellFormatter
{
    /// <summary>Cell text for a dimension the clause does not constrain.</summary>
    internal const string Any = "any";

    /// <summary>Prefix of an exclusion list.</summary>
    private const string AllExceptPrefix = "all except ";

    /// <summary>Canonical principal types, matched case-insensitively.</summary>
    private static readonly string[] KnownPrincipalTypes = ["User", "Group", "ServicePrincipal"];

    /// <summary>
    /// Returns the plural label of a dimension as used in warnings and the change list.
    /// </summary>
    /// <param name="dimension">The dimension.</param>
    /// <returns>The label.</returns>
    internal static string Label(ConstraintDimension dimension) => dimension switch
    {
        ConstraintDimension.Roles => "roles",
        ConstraintDimension.PrincipalTypes => "principal types",
        _ => "principals",
    };

    /// <summary>
    /// Reads the constraint set of one dimension from a clause.
    /// </summary>
    /// <param name="clause">The clause.</param>
    /// <param name="dimension">The dimension.</param>
    /// <returns>The set, or <c>null</c> when the dimension is not constrained.</returns>
    internal static ConstraintSet? Get(DelegationClause clause, ConstraintDimension dimension) => dimension switch
    {
        ConstraintDimension.Roles => clause.Roles,
        ConstraintDimension.PrincipalTypes => clause.PrincipalTypes,
        _ => clause.Principals,
    };

    /// <summary>
    /// Formats a whole cell: <c>any</c>, a list, or <c>all except</c> a list.
    /// </summary>
    /// <param name="set">The constraint set, or <c>null</c> for any.</param>
    /// <param name="dimension">The dimension.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>Escaped markdown.</returns>
    internal static ConditionText FormatCell(ConstraintSet? set, ConstraintDimension dimension, ConditionReferences references)
    {
        if (set is null)
        {
            return ConditionText.Literal(Any);
        }

        var values = FormatValues(set.Values, dimension, references);
        return set.IsExclusion ? AllExceptPrefix + values : values;
    }

    /// <summary>
    /// Formats values joined with a comma, in the given order (D5).
    /// </summary>
    /// <param name="values">The values.</param>
    /// <param name="dimension">The dimension.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>Escaped markdown.</returns>
    internal static ConditionText FormatValues(IEnumerable<string> values, ConstraintDimension dimension, ConditionReferences references)
        => ConditionText.Join(", ", values.Select(value => FormatValue(value, dimension, references)));

    /// <summary>
    /// Formats one value: a resolved name with its icon, a known principal type with its icon,
    /// or the raw value. Unresolved IDs stay visible as code spans (R5).
    /// </summary>
    /// <param name="value">The value as written in the condition.</param>
    /// <param name="dimension">The dimension.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>Escaped markdown.</returns>
    internal static ConditionText FormatValue(string value, ConstraintDimension dimension, ConditionReferences references)
    {
        if (dimension == ConstraintDimension.PrincipalTypes)
        {
            var known = Array.Find(KnownPrincipalTypes, type => string.Equals(type, value, StringComparison.OrdinalIgnoreCase));
            return known is null
                ? ConditionText.Text(value)
                : ConditionText.Literal($"{MarkdownHelpers.GetPrincipalIcon(known)}{MarkdownHelpers.NonBreakingSpace}{known}");
        }

        var name = references.Find(value)?.DisplayName;
        return name is null ? ConditionText.Code(value) : ConditionText.Text(name);
    }

    /// <summary>
    /// Escapes free text, such as a mapping-file name, so it is literal in a table cell and in a list item.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Escaped markdown.</returns>
    internal static string EscapeText(string text)
        => MarkdownHelpers.EscapeMarkdownTableCell(text)
            .Replace("*", "\\*", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal)
            .Replace("]", "\\]", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>
    /// Writes a condition text as markdown: fixed wording as it is, plan text escaped for a table cell, code as a code
    /// span.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The markdown.</returns>
    internal static string Markdown(ConditionText text)
        => string.Concat(text.Parts.Select(part => part.Kind switch
        {
            ConditionPartKind.Text => EscapeText(part.Value),
            ConditionPartKind.Code => MarkdownHelpers.FormatCodeTable(part.Value),
            _ => part.Value,
        }));
}
