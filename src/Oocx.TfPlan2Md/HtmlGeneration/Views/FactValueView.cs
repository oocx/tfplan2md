using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the value of a fact a provider view shows outside the attribute table.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class FactValueView
{
    /// <summary>
    /// Writes a fact value: masked, known only after apply, or formatted like an attribute value.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="attribute">The attribute path, which selects the formatting.</param>
    /// <param name="value">The value from the masked state or the row.</param>
    /// <param name="row">The attribute row the fact shows, or <c>null</c>.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, string attribute, string value, AttributeChangeModel? row)
    {
        if (ElementTableBuilder.IsMasked(value) || (row is not null && context.IsMasked(change, row)))
        {
            ValueView.WriteScalar(context.Writer, SensitiveValueTokens.Placeholder, isSensitive: true);
        }
        else if (KnownAfterApplyChip.Is(value))
        {
            ValueView.WriteScalar(context.Writer, value, isSensitive: false, popovers: context.Popovers);
        }
        else
        {
            ElementTableView.WriteItem(context, change, attribute, value, edit: null);
        }
    }
}
