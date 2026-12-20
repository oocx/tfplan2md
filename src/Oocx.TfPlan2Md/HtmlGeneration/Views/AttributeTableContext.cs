using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// What the rows of one resource's tables share.
/// </summary>
/// <param name="Change">The resource.</param>
/// <param name="Report">The report context.</param>
internal sealed record AttributeTableContext(ResourceChangeModel Change, HtmlReportContext Report)
{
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
}
