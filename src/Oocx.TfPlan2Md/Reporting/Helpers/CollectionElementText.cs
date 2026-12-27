using System.Globalization;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.Helpers;

/// <summary>
/// The display text of one element of a primitive collection, shared by the markdown and HTML reports.
/// </summary>
/// <remarks>
/// Related feature: docs/features/148-compact-collection-diffs/specification.md, docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class CollectionElementText
{
    /// <summary>The text shown in place of a masked element.</summary>
    internal const string SensitivePlaceholder = "(sensitive)";

    /// <summary>
    /// Returns the text of an element. Strings that would read as another type are quoted when the collection mixes
    /// kinds, and empty strings are always quoted, so each element stays recognisable.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="quoteAmbiguous">Whether to quote strings that look like numbers, booleans or <c>null</c>.</param>
    /// <returns>The display text.</returns>
    internal static string Of(CollectionElementModel element, bool quoteAmbiguous)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.IsMasked)
        {
            return SensitivePlaceholder;
        }

        var value = element.Value;
        if (value is null)
        {
            return "null";
        }

        if (element.Kind != JsonValueKind.String)
        {
            return value;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            return $"\"{value}\"";
        }

        var looksLikeOtherType = quoteAmbiguous
            && (value is "true" or "false" or "null"
                || double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _));
        return looksLikeOtherType ? $"\"{value}\"" : value;
    }
}
