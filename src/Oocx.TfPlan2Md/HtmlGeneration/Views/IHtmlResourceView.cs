using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// A provider's HTML view of one resource type, written into the generic resource card.
/// </summary>
/// <remarks>
/// Completeness by construction (ADR-013): a view claims an attribute row only by writing it in full; every row it
/// does not claim stays in the generic attribute table. Providers register views through
/// <c>IHtmlResourceViewProvider</c>; this namespace never depends on the providers.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.4, §3.7 step 4).
/// </remarks>
internal interface IHtmlResourceView
{
    /// <summary>Gets the Terraform resource type the view writes.</summary>
    string ResourceType { get; }

    /// <summary>
    /// Prepares the view of a resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <returns>The view's parts, or <c>null</c> to show the resource in the generic view, as markdown does then.</returns>
    HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change);
}

/// <summary>
/// The parts a provider view adds to a resource card, and the attribute rows it writes itself.
/// </summary>
internal sealed class HtmlResourceViewParts
{
    /// <summary>Gets the attribute rows the view writes in full; the generic table leaves them out.</summary>
    internal IReadOnlySet<AttributeChangeModel> Claimed { get; init; } = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);

    /// <summary>Gets the writer of the content above the generic attribute table, or <c>null</c>.</summary>
    internal Action<HtmlReportContext>? WriteBeforeTable { get; init; }

    /// <summary>Gets the writer of the content below the generic attribute table, or <c>null</c>.</summary>
    internal Action<HtmlReportContext>? WriteAfterTable { get; init; }

    /// <summary>
    /// Gets the view's formatting of a visible scalar row that the shared formatters leave as it is (the row, and whether it
    /// is the side before the change), or <c>null</c>. The shared formatters come first, so a name from the plan or the
    /// mapping is never replaced. Never called for a masked row.
    /// </summary>
    internal Func<AttributeChangeModel, bool, DisplayValue?>? RowDisplay { get; init; }

    /// <summary>Gets whether the card starts open regardless of <c>--details</c>, or <c>null</c> for the default.</summary>
    internal bool? Open { get; init; }

    /// <summary>
    /// Gets the top-level attributes the attribute table shows first, in this order; the other rows follow in plan
    /// order. <c>null</c> keeps the plan order.
    /// </summary>
    internal IReadOnlyList<string>? RowOrder { get; init; }
}
