using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes attribute values: scalars as <c>&lt;code&gt;</c>, collections as lists, removed and added parts as
/// <c>&lt;del&gt;</c> and <c>&lt;ins&gt;</c>.
/// </summary>
/// <remarks>
/// Values are written as text; sensitive-value tokens become <c>(sensitive)</c> inside <see cref="HtmlWriter.Text"/>.
/// The semantic icons, Azure resource ID formatting and GUID name resolution of the markdown report are not applied
/// yet; they come when the value formatters return structured values (§3.4).
/// Related feature: docs/features/010 (unchanged values), 106 (known after apply), 148 (compact collection diffs),
/// docs/features/171-html-output/architecture.md (§3.4 structured values, §3.5.2 markup).
/// </remarks>
internal static class ValueView
{
    /// <summary>The prefix of the values that are known only after apply.</summary>
    private const string KnownAfterApplyPrefix = "(known after apply";

    /// <summary>The text of a value that is known only after apply.</summary>
    private const string KnownAfterApply = "(known after apply)";

    /// <summary>
    /// Writes a scalar value, or <c>-</c> when there is none.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The value.</param>
    /// <param name="isSensitive">Whether the value is masked.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c> for none.</param>
    internal static void WriteScalar(HtmlWriter html, string? value, bool isSensitive, string? edit = null)
    {
        if (string.IsNullOrEmpty(value))
        {
            html.Text("-");
            return;
        }

        if (edit is not null)
        {
            html.Start(edit);
        }

        html.Start("code");
        if (isSensitive)
        {
            html.Attribute("data-kind", "sensitive");
        }
        else if (value.StartsWith(KnownAfterApplyPrefix, StringComparison.Ordinal))
        {
            html.Attribute("data-kind", "unknown");
        }

        html.Text(value).End();
        if (edit is not null)
        {
            html.End();
        }
    }

    /// <summary>
    /// Writes one side of a primitive collection.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="attribute">The attribute row with its collection.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    /// <param name="withMarkers">Whether to mark removed and added elements (two-sided tables).</param>
    internal static void WriteCollection(HtmlWriter html, AttributeChangeModel attribute, bool beforeSide, bool withMarkers)
    {
        var collection = attribute.Collection!;
        if (TryWriteWholeState(html, attribute, beforeSide))
        {
            return;
        }

        var quoteAmbiguous = collection.HasMixedKinds;
        html.Start("ul", "collection");
        foreach (var element in beforeSide ? collection.Before : collection.After)
        {
            html.Start("li");
            var edit = !withMarkers ? null : element.Status switch
            {
                CollectionElementStatus.Removed => "del",
                CollectionElementStatus.Added => "ins",
                _ => null,
            };
            WriteScalar(html, CollectionElementText.Of(element, quoteAmbiguous), element.IsMasked, edit);
            html.End();
        }

        if (withMarkers && !beforeSide && collection.OrderChanged)
        {
            html.Element("li", "🔀\u00A0order changed");
        }

        html.End();
    }

    /// <summary>
    /// Writes a side whose collection has no elements to list: masked, unknown, absent, null or empty.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="attribute">The attribute row with its collection.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    /// <returns><c>true</c> when the side was written; <c>false</c> when it has elements to list.</returns>
    private static bool TryWriteWholeState(HtmlWriter html, AttributeChangeModel attribute, bool beforeSide)
    {
        var collection = attribute.Collection!;
        var text = beforeSide ? attribute.Before : attribute.After;
        switch (beforeSide ? collection.BeforeState : collection.AfterState)
        {
            case CollectionState.Masked:
                // The row text keeps the visible elements of a partly masked collection; a collection without row
                // text, such as a drifted one, shows the placeholder.
                WriteScalar(html, string.IsNullOrEmpty(text) ? CollectionElementText.SensitivePlaceholder : text, isSensitive: true);
                return true;
            case CollectionState.Unknown:
                WriteScalar(html, string.IsNullOrEmpty(text) ? KnownAfterApply : text, isSensitive: false);
                return true;
            case CollectionState.Absent:
                html.Text("-");
                return true;
            case CollectionState.Null:
                html.Code("null");
                return true;
            case CollectionState.Empty:
                html.Code("[]");
                return true;
            default:
                return false;
        }
    }
}
