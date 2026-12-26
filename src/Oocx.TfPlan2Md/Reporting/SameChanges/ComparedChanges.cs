using System.Globalization;
using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.SameChanges;

/// <summary>
/// Reads the changes of a resource for a comparison with other resources.
/// </summary>
/// <remarks>
/// The rows of the report are the base, because they match list elements by name. The raw states are the check: an
/// attribute that changes without a row is a change too, so a resource that differs never counts as equal.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads every kind of change of a resource (docs/features/171-html-output/).")]
internal static class ComparedChanges
{
    /// <summary>The separator between the parts of a key; no Terraform value contains it unescaped.</summary>
    internal const char Separator = '\u0000';

    /// <summary>
    /// Reads the changes of a resource.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The changes, attribute rows first.</returns>
    internal static List<ComparedChange> Of(ResourceChangeModel change)
    {
        var rows = change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Concat(change.SecondaryAttributeChanges)
            .Where(row => !row.IsUnchanged)
            .ToList();
        var changes = rows.ConvertAll(row => new ComparedChange(KeyOf(row), row));
        changes.AddRange(ChangesWithoutRow.Of(change, rows));
        if (change.HasImport)
        {
            changes.Add(Fact("📥\u00A0Is imported"));
        }

        if (change.MovedFromAddress is not null)
        {
            changes.Add(Fact("🔀\u00A0Is moved"));
        }

        if (change.Actions.Count > 0)
        {
            changes.Add(Fact("🎬\u00A0Runs " + string.Join(", ", change.Actions.Select(action => action.Invocation.Address).Order(StringComparer.Ordinal))));
        }

        return changes;
    }

    /// <summary>
    /// Creates a change that is a fact about the resource.
    /// </summary>
    /// <param name="text">The fact, which is also what is compared.</param>
    /// <returns>The change.</returns>
    private static ComparedChange Fact(string text) => new(text, null, text);

    /// <summary>
    /// Builds the key of an attribute row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The key, or <c>null</c> if a side is sensitive or known only after apply.</returns>
    internal static string? KeyOf(AttributeChangeModel row)
    {
        if (row.IsSensitive || IsPlaceholder(row.Before) || IsPlaceholder(row.After))
        {
            return null;
        }

        var key = new StringBuilder(row.Name);
        if (row.Collection is not { } collection)
        {
            Append(key, row.Kinds.Before, row.Before);
            Append(key, row.Kinds.After, row.After);
            return key.ToString();
        }

        if (collection.IsUnresolved || !AppendSide(key, collection.BeforeState, collection.Before) || !AppendSide(key, collection.AfterState, collection.After))
        {
            return null;
        }

        return key.ToString();
    }

    /// <summary>
    /// Appends one side of a list.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="state">The state of the list on this side.</param>
    /// <param name="elements">Its elements.</param>
    /// <returns><c>true</c> if the whole side is known and visible.</returns>
    private static bool AppendSide(StringBuilder key, CollectionState state, IReadOnlyList<CollectionElementModel> elements)
    {
        if (state is CollectionState.Unknown or CollectionState.Masked)
        {
            return false;
        }

        key.Append(Separator).Append((int)state).Append(Separator).Append(elements.Count);
        foreach (var element in elements)
        {
            if (element.IsMasked || element.Status == CollectionElementStatus.Unknown)
            {
                return false;
            }

            Append(key, element.Kind, element.Value);
        }

        return true;
    }

    /// <summary>
    /// Appends a value. The length keeps two values apart whose texts together are the same.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="kind">The JSON kind.</param>
    /// <param name="value">The value.</param>
    private static void Append(StringBuilder key, JsonValueKind kind, string? value)
        => key.Append(Separator).Append((int)kind).Append(Separator)
            .Append((value?.Length ?? -1).ToString(CultureInfo.InvariantCulture)).Append(Separator).Append(value);

    /// <summary>
    /// Tells whether the text of a row stands for a value that the report does not show.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns><c>true</c> for a placeholder. A plan value that reads like one is not compared either, which is the safe direction.</returns>
    private static bool IsPlaceholder(string? value)
        => value is not null && (value.StartsWith(SensitiveValueTokens.Placeholder[..^1], StringComparison.Ordinal) || SensitiveValueTokens.KnownAfterApplyLabel(value) is not null);
}
