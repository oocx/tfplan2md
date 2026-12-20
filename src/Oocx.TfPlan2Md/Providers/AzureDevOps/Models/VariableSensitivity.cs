using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Reads per-element sensitivity marks of Azure DevOps variable lists (<c>variable</c>, <c>secret_variable</c>).
/// </summary>
/// <remarks>
/// A sensitive attribute inside a Terraform set marks the whole set (<c>"variable": true</c>), and real plans carry only
/// that whole-set mark for these lists because <c>secret_value</c> is sensitive. Masking every variable for it would hide
/// all non-secret variables, so a whole-set mark is ignored here and secrets are masked by <c>is_secret</c> and the
/// <c>secret_variable</c> list instead. Marks on single elements or fields are honoured (Maintainer decision 2 in
/// docs/issues/167-rendering-fixes/analysis.md, D2).
/// </remarks>
internal static class VariableSensitivity
{
    /// <summary>Placeholder for a masked variable name or value.</summary>
    internal const string MaskedText = "(sensitive)";

    /// <summary>Table cell for a masked variable field.</summary>
    internal const string MaskedCell = "`" + MaskedText + "`";

    /// <summary>The masked fields of an element without marks.</summary>
    private static readonly IReadOnlySet<string> NoMaskedFields = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the sensitivity marks of one list element.
    /// </summary>
    /// <param name="sensitivity">The side's <c>before_sensitive</c>/<c>after_sensitive</c> structure, or <c>null</c> when values are shown.</param>
    /// <param name="listName">The variable list attribute.</param>
    /// <param name="index">The element index in the state array.</param>
    /// <returns>
    /// The element's marks (<c>true</c> or an object of field marks), <c>true</c> when the whole resource is sensitive, or
    /// <c>null</c> when the element has none.
    /// </returns>
    internal static JsonElement? ElementMarks(object? sensitivity, string listName, int index)
    {
        // A whole-resource mark covers every field of every element (code review round 3, blocker 1).
        if (sensitivity is JsonElement { ValueKind: JsonValueKind.True } wholeResource)
        {
            return wholeResource;
        }

        if (sensitivity is not JsonElement { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty(listName, out var list)
            || list.ValueKind != JsonValueKind.Array
            || index >= list.GetArrayLength())
        {
            return null;
        }

        var element = list[index];
        return SensitiveStateMasker.HasTrueMark(element) ? element : null;
    }

    /// <summary>
    /// Checks whether a field of an element is marked sensitive, directly, beneath it, or through the whole element.
    /// </summary>
    /// <param name="marks">The element's marks from <see cref="ElementMarks"/>.</param>
    /// <param name="field">The field name.</param>
    /// <returns><c>true</c> when the field must be masked.</returns>
    internal static bool IsMarked(JsonElement? marks, string field)
        => marks is { } element
           && (element.ValueKind == JsonValueKind.True
               || (element.ValueKind == JsonValueKind.Object
                   && element.TryGetProperty(field, out var fieldMarks)
                   && SensitiveStateMasker.HasTrueMark(fieldMarks)));

    /// <summary>
    /// Returns the column fields of an element that a sensitivity mark covers.
    /// </summary>
    /// <param name="marks">The element's marks from <see cref="ElementMarks"/>.</param>
    /// <param name="fields">The fields shown in table columns.</param>
    /// <returns>The masked fields; empty when the element has no marks.</returns>
    internal static IReadOnlySet<string> MaskedFields(JsonElement? marks, IEnumerable<string> fields)
        => marks is null
            ? NoMaskedFields
            : fields.Where(field => IsMarked(marks, field)).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Returns the masked placeholder cell when the field is masked, otherwise the formatted cell.
    /// </summary>
    /// <param name="maskedFields">The element's masked fields.</param>
    /// <param name="field">The column field.</param>
    /// <param name="cell">The formatted cell.</param>
    /// <returns>The cell to display.</returns>
    internal static string Cell(IReadOnlySet<string> maskedFields, string field, string cell)
        => maskedFields.Contains(field) ? MaskedCell : cell;

    /// <summary>
    /// Returns the masked placeholder cell when the field is masked on either side, otherwise the formatted diff cell.
    /// </summary>
    /// <param name="before">The before element's masked fields.</param>
    /// <param name="after">The after element's masked fields.</param>
    /// <param name="field">The column field.</param>
    /// <param name="diffCell">Formats the diff cell; only called when neither side is masked.</param>
    /// <returns>The cell to display.</returns>
    internal static string DiffCell(IReadOnlySet<string> before, IReadOnlySet<string> after, string field, Func<string> diffCell)
        => before.Contains(field) || after.Contains(field) ? MaskedCell : diffCell();

    /// <summary>
    /// Replaces the values of masked extra attributes with the masked placeholder, for display only; comparisons use
    /// the raw extras so a change of a masked extra still shows as a modified row.
    /// </summary>
    /// <param name="extras">The uncolumned attributes of an element.</param>
    /// <param name="maskedFields">The element's masked fields, shared with its counterpart on the other side.</param>
    /// <returns>The extras to display.</returns>
    internal static IReadOnlyDictionary<string, string>? MaskExtras(IReadOnlyDictionary<string, string>? extras, IReadOnlySet<string> maskedFields)
        => extras is null || maskedFields.Count == 0
            ? extras
            : extras.ToDictionary(entry => entry.Key, entry => maskedFields.Contains(entry.Key) ? MaskedText : entry.Value, StringComparer.Ordinal);

    /// <summary>
    /// Applies the either-side rule to variables that exist on both sides: a field masked on one side is masked on both,
    /// so unchanged rows, diff rows and summaries never show a value or name that the other side marks sensitive
    /// (code review round 3, blockers 1 and 2).
    /// </summary>
    /// <typeparam name="T">The variable record type.</typeparam>
    /// <param name="before">The before variables.</param>
    /// <param name="after">The after variables.</param>
    /// <param name="nameOf">Returns the raw name that pairs a before and an after variable.</param>
    /// <param name="masksOf">Returns the masked fields of a variable.</param>
    /// <param name="withMasks">Returns a copy of a variable with other masked fields.</param>
    /// <returns>Both lists with the masked fields of paired variables united.</returns>
    internal static (IReadOnlyList<T> Before, IReadOnlyList<T> After) ShareMasks<T>(
        IReadOnlyList<T> before,
        IReadOnlyList<T> after,
        Func<T, string> nameOf,
        Func<T, IReadOnlySet<string>> masksOf,
        Func<T, IReadOnlySet<string>, T> withMasks)
    {
        var shared = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var variable in before.Concat(after))
        {
            if (!shared.TryGetValue(nameOf(variable), out var masks))
            {
                masks = new HashSet<string>(StringComparer.Ordinal);
                shared[nameOf(variable)] = masks;
            }

            masks.UnionWith(masksOf(variable));
        }

        T Share(T variable) => shared[nameOf(variable)].Count == masksOf(variable).Count ? variable : withMasks(variable, shared[nameOf(variable)]);
        return (before.Select(Share).ToList(), after.Select(Share).ToList());
    }
}
