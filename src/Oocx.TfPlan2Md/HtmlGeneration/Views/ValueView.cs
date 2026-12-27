using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes attribute values: scalars as <c>&lt;code&gt;</c>, collections as lists, removed and added parts as
/// <c>&lt;del&gt;</c> and <c>&lt;ins&gt;</c>.
/// </summary>
/// <remarks>
/// Values are written as text; sensitive-value tokens become <c>(sensitive)</c> inside <see cref="HtmlWriter.Text"/>.
/// Semantic icons, readable Azure resource IDs and resolved names come as a <see cref="Reporting.Values.DisplayValue"/>
/// from the value formatter; a value without one is shown as it is (§3.4).
/// Related feature: docs/features/010 (unchanged values), 106 (known after apply), 148 (compact collection diffs),
/// docs/features/171-html-output/architecture.md (§3.4 structured values, §3.5.2 markup).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes every form of a value with the shared popover and explanation views (docs/features/171-html-output/).")]
internal static class ValueView
{
    /// <summary>The text of a value that is known only after apply.</summary>
    private const string KnownAfterApply = "(known after apply)";

    /// <summary>
    /// Writes a scalar value, or <c>-</c> when there is none.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The value.</param>
    /// <param name="isSensitive">Whether the value is masked.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c> for none.</param>
    /// <param name="popovers">The resource's popovers, which hold the reference of a value known only after apply;
    /// <c>null</c> to show the reference in the chip.</param>
    internal static void WriteScalar(HtmlWriter html, string? value, bool isSensitive, string? edit = null, ValuePopovers? popovers = null)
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

        if (isSensitive)
        {
            html.StartCode(value).Attribute("data-kind", "sensitive").Text(value).End();
        }
        else if (KnownAfterApplyChip.Is(value))
        {
            WriteUnknown(html, value, popovers);
        }
        else
        {
            html.StartCode(value).Text(value).End();
        }

        if (edit is not null)
        {
            html.End();
        }
    }

    /// <summary>
    /// Writes a value that is known only after apply as a compact chip: <c>⏳ known after apply</c>, or the short name
    /// of the referenced resource (<c>⏳ new_a</c>) whose popover holds the whole reference. Without popovers the chip
    /// shows the reference (171 second round of preview feedback, item 3).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The value, such as <c>(known after apply: azurerm_ip_group.new_a)</c>.</param>
    /// <param name="popovers">The resource's popovers, or <c>null</c>.</param>
    /// <param name="name">The display name of the referenced resource (<c>📍 Corporate egress</c>), which the chip shows
    /// instead of its Terraform name; <c>null</c> when it has none.</param>
    internal static void WriteUnknown(HtmlWriter html, string value, ValuePopovers? popovers, string? name = null)
    {
        var reference = KnownAfterApplyChip.Reference(value);
        if (reference is not null && popovers?.TryWriteUnknown(html, reference, name) == true)
        {
            return;
        }

        var text = KnownAfterApplyChip.Icon + "\u00A0" + KnownAfterApplyChip.Text + (reference is null ? string.Empty : ": " + reference);
        html.StartCode(text).Attribute("data-kind", "unknown").Text(text).End();
    }

    /// <summary>
    /// Writes a value with its display parts when it has them: icons, readable Azure resource IDs and resolved names.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="display">The display value, or <c>null</c> to write <paramref name="value"/> as it is.</param>
    /// <param name="value">The value.</param>
    /// <param name="isSensitive">Whether the value is masked; a masked value never shows display parts.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c> for none.</param>
    /// <param name="popovers">The resource's popovers, which turn resolved names into buttons; <c>null</c> for plain parts.</param>
    /// <param name="explanation">The explanation of the value, or <c>null</c>.</param>
    internal static void WriteValue(HtmlWriter html, DisplayValue? display, string? value, bool isSensitive, string? edit = null, ValuePopovers? popovers = null, ValueExplanation? explanation = null)
    {
        // A masked value is never explained: it is never looked at (R7).
        if (!isSensitive && explanation is not null)
        {
            ExplanationView.WriteInvoker(html, explanation, value!, display, edit);
            return;
        }

        if (!isSensitive && popovers?.TryWriteLink(html, path: null, value, display, edit) == true)
        {
            return;
        }

        if (display is null || isSensitive)
        {
            WriteScalar(html, value, isSensitive, edit, popovers);
            return;
        }

        if (edit is not null)
        {
            html.Start(edit);
        }

        if (KnownAfterApplyChip.Is(value))
        {
            WriteUnknown(html, value!, popovers, display.Parts[0].Text);
        }
        else if (popovers is null)
        {
            WriteParts(html, display);
        }
        else
        {
            popovers.WriteParts(html, display);
        }

        if (edit is not null)
        {
            html.End();
        }

        popovers?.WriteFullValueButton(html, value, display);
    }

    /// <summary>
    /// Writes the parts of a display value: code parts as code, text parts as text, a readable Azure resource ID
    /// without the words its icons say (<see cref="ScopeParts"/>).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="display">The display value.</param>
    internal static void WriteParts(HtmlWriter html, DisplayValue display)
    {
        foreach (var (part, iconName) in ScopeParts.Of(display))
        {
            if (part.Kind == DisplayPartKind.Code)
            {
                ScopeParts.WriteCode(html, part.Text, iconName);
                AddressNameView.Write(html, part.AddressName);
            }
            else
            {
                html.Text(part.Text);
            }
        }
    }

    /// <summary>
    /// Writes one side of a primitive collection, with its elements as they are.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="attribute">The attribute row with its collection.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    /// <param name="withMarkers">Whether to mark removed and added elements.</param>
    internal static void WriteCollection(HtmlWriter html, AttributeChangeModel attribute, bool beforeSide, bool withMarkers)
        => WriteCollection(html, attribute, beforeSide, withMarkers, display: null, popovers: null, explanations: null);

    /// <summary>
    /// Writes one side of a primitive collection.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="attribute">The attribute row with its collection.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    /// <param name="withMarkers">Whether to mark removed and added elements (two-sided tables).</param>
    /// <param name="display">Formats a visible element from the element and its text, or <c>null</c> to show elements as they are.</param>
    /// <param name="popovers">The resource's popovers, or <c>null</c>.</param>
    /// <param name="explanations">Explains the elements, or <c>null</c>.</param>
    internal static void WriteCollection(
        HtmlWriter html,
        AttributeChangeModel attribute,
        bool beforeSide,
        bool withMarkers,
        Func<CollectionElementModel, string, DisplayValue?>? display,
        ValuePopovers? popovers,
        AttributeExplanations? explanations)
    {
        var collection = attribute.Collection!;
        if (TryWriteWholeState(html, attribute, beforeSide, popovers))
        {
            return;
        }

        var quoteAmbiguous = collection.HasMixedKinds;

        var elementExplanations = explanations?.ForElements(collection, beforeSide, withMarkers);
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
            var text = CollectionElementText.Of(element, quoteAmbiguous);
            WriteValue(html, element.IsMasked || display is null ? null : display(element, text), text, element.IsMasked, edit, popovers, element.IsMasked ? null : elementExplanations?.Invoke(element));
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
    /// <param name="popovers">The resource's popovers, or <c>null</c>.</param>
    /// <returns><c>true</c> when the side was written; <c>false</c> when it has elements to list.</returns>
    private static bool TryWriteWholeState(HtmlWriter html, AttributeChangeModel attribute, bool beforeSide, ValuePopovers? popovers)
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
                WriteScalar(html, string.IsNullOrEmpty(text) ? KnownAfterApply : text, isSensitive: false, popovers: popovers);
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
