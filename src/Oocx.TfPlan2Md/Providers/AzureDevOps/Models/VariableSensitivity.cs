using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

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
    /// <returns>The element's marks (<c>true</c> or an object of field marks), or <c>null</c> when the element has none.</returns>
    internal static JsonElement? ElementMarks(object? sensitivity, string listName, int index)
    {
        if (sensitivity is not JsonElement { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty(listName, out var list)
            || list.ValueKind != JsonValueKind.Array
            || index >= list.GetArrayLength())
        {
            return null;
        }

        var element = list[index];
        return SensitiveStateFilter.HasTrueMark(element) ? element : null;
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
                   && SensitiveStateFilter.HasTrueMark(fieldMarks)));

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
    /// Replaces the values of marked extra attributes with the masked placeholder.
    /// </summary>
    /// <param name="extras">The uncolumned attributes of an element.</param>
    /// <param name="marks">The element's marks from <see cref="ElementMarks"/>.</param>
    /// <returns>The extras to display.</returns>
    internal static IReadOnlyDictionary<string, string> MaskExtras(IReadOnlyDictionary<string, string> extras, JsonElement? marks)
        => marks is null
            ? extras
            : extras.ToDictionary(entry => entry.Key, entry => IsMarked(marks, entry.Key) ? MaskedText : entry.Value);
}
