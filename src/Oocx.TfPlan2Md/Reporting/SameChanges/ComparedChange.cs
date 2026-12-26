namespace Oocx.TfPlan2Md.Reporting.SameChanges;

/// <summary>
/// One change of a resource, in the form in which resources are compared.
/// </summary>
/// <param name="Key">
/// The text that two equal changes share, or <c>null</c> for a change that never counts as equal: a value is sensitive,
/// known only after apply, or could not be compared (R7). The key is only compared and never shown.
/// </param>
/// <param name="Row">The attribute row, or <c>null</c> for a change without one.</param>
/// <param name="Text">The description of a change without a row.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
internal sealed record ComparedChange(string? Key, AttributeChangeModel? Row, string? Text = null)
{
    /// <summary>
    /// Gets a value indicating whether the change usually belongs to a row that is listed anyway, such as the empty lists
    /// of an added rule. It is compared, but listed only when nothing else tells two resources apart.
    /// </summary>
    internal bool IsDetail { get; init; }
}
