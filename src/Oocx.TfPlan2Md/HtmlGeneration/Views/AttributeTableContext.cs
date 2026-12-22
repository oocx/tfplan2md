using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// What the rows of one resource's tables share.
/// </summary>
/// <param name="Change">The resource.</param>
/// <param name="Report">The report context.</param>
internal sealed record AttributeTableContext(ResourceChangeModel Change, HtmlReportContext Report)
{
    /// <summary>Gets the rows a provider view writes itself, which the generic table leaves out; empty for none.</summary>
    internal IReadOnlySet<AttributeChangeModel> Claimed { get; init; } = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);

    /// <summary>Gets a provider view's formatting of a row the shared formatters leave as it is, or <c>null</c> (<see cref="HtmlResourceViewParts.RowDisplay"/>).</summary>
    internal Func<AttributeChangeModel, bool, DisplayValue?>? RowDisplay { get; init; }

    /// <summary>Gets a value indicating whether the table shows before and after.</summary>
    internal bool TwoSided { get; } = Change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);

    /// <summary>
    /// Decides whether a row is a tag shown in the tag list instead of the table, as in markdown: only for created,
    /// destroyed and forgotten resources.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns><c>true</c> for a tag row of a one-sided table.</returns>
    internal bool IsTag(AttributeChangeModel row)
        => !TwoSided && row.Collection is null && !row.IsLarge
            && (row.Name.StartsWith("tags.", StringComparison.Ordinal) || row.Name.StartsWith("tags[\"", StringComparison.Ordinal));

    /// <summary>
    /// Returns whether a row's value must show as <c>(sensitive)</c>.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns><c>true</c> when Terraform or a provider hides the value.</returns>
    internal bool IsMasked(AttributeChangeModel row) => Report.IsMasked(Change, row);

    /// <summary>
    /// Formats a visible scalar value of a row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="value">The value of one side.</param>
    /// <param name="beforeSide">Whether it is the value before the change.</param>
    /// <returns>The display value, or <c>null</c> when the value is shown as it is.</returns>
    internal DisplayValue? Display(AttributeChangeModel row, string? value, bool beforeSide)
        => Report.Values.Format(Change, row.SourcePath, value)
            ?? (string.IsNullOrEmpty(value) || HtmlValues.IsPlaceholder(value) ? null : RowDisplay?.Invoke(row, beforeSide));

    /// <summary>
    /// Returns the formatter of a row's visible collection elements, with the attribute paths the markdown report uses.
    /// </summary>
    /// <param name="row">The row with a collection.</param>
    /// <returns>The element formatter.</returns>
    internal Func<CollectionElementModel, string, DisplayValue?> ElementDisplay(AttributeChangeModel row)
        => (element, text) => ElementValue(row, element, text);

    /// <summary>
    /// Formats one visible collection element.
    /// </summary>
    /// <param name="row">The row with a collection.</param>
    /// <param name="element">The element.</param>
    /// <param name="text">The element text.</param>
    /// <returns>The display value, or <c>null</c> when the element is shown as it is.</returns>
    private DisplayValue? ElementValue(AttributeChangeModel row, CollectionElementModel element, string text)
        => ShownValues.ElementValue(row, element, text) is { } shown ? Report.Values.Format(Change, shown.Key, shown.Value) : null;
}
