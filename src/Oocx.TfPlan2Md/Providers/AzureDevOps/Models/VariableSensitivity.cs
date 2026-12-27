using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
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
    /// <summary>The text for the value of a secret variable.</summary>
    private const string HiddenText = "(sensitive / hidden)";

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
    /// Returns every field that the marks of an element name, also one that the element itself lacks.
    /// </summary>
    /// <param name="marks">The element's marks, or <c>null</c>.</param>
    /// <param name="fields">The fields that a mark on the whole element covers.</param>
    /// <returns>The marked fields.</returns>
    internal static IReadOnlySet<string> MarkedFields(JsonElement? marks, IEnumerable<string> fields)
        => MaskedFields(marks, marks is { ValueKind: JsonValueKind.Object } element ? element.EnumerateObject().Select(field => field.Name) : fields);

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
    /// Returns the cell of a changed field. A side that is marked is hidden; the other side stays visible.
    /// </summary>
    /// <param name="before">The masked fields before the change.</param>
    /// <param name="after">The masked fields after the change.</param>
    /// <param name="field">The field.</param>
    /// <param name="diffCell">The cell when no side is marked.</param>
    /// <param name="beforeText">The text before the change.</param>
    /// <param name="afterText">The text after the change.</param>
    /// <param name="format">The diff format.</param>
    /// <returns>The cell.</returns>
    internal static string DiffCell(
        IReadOnlySet<string> before,
        IReadOnlySet<string> after,
        string field,
        string diffCell,
        string? beforeText,
        string? afterText,
        string format)
        => (before.Contains(field), after.Contains(field)) switch
        {
            (true, true) => MaskedCell,
            (false, false) => diffCell,
            (true, false) => MarkdownHelpers.FormatDiff(MaskedText, TextOrDash(afterText), format),
            _ => MarkdownHelpers.FormatDiff(TextOrDash(beforeText), MaskedText, format)
        };

    /// <summary>
    /// Returns the cell of a changed value of which at least one side is secret or marked. The other side stays visible.
    /// </summary>
    /// <param name="before">The value before the change, or <c>null</c> when it is hidden.</param>
    /// <param name="after">The value after the change, or <c>null</c> when it is hidden.</param>
    /// <param name="isSecret">Whether the variable is a secret variable on at least one side.</param>
    /// <param name="format">The diff format.</param>
    /// <returns>The cell.</returns>
    internal static string ValueCell(string? before, string? after, bool isSecret, string format)
    {
        var hiddenText = isSecret ? HiddenText : MaskedText;
        return string.IsNullOrEmpty(before) && string.IsNullOrEmpty(after)
            ? $"`{hiddenText}`"
            : MarkdownHelpers.FormatDiff(before ?? hiddenText, after ?? hiddenText, format);
    }

    /// <summary>
    /// Returns a text, or a dash when it is empty.
    /// </summary>
    private static string TextOrDash(string? text) => string.IsNullOrEmpty(text) ? "-" : text;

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
}
