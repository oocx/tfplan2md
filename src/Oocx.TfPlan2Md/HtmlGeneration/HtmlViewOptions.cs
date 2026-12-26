namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Says which of the switchable views the HTML report has. Every view is on unless a run switches it off.
/// </summary>
/// <remarks>
/// A view and its command-line option are added together, so no option is accepted without effect.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags).
/// </remarks>
internal sealed record HtmlViewOptions
{
    /// <summary>Gets a value indicating whether the summary of a large plan ends with a map of all resources.</summary>
    internal bool ChangeMap { get; init; } = true;

    /// <summary>Gets a value indicating whether resources that change in the same way are listed as groups.</summary>
    internal bool SameChanges { get; init; } = true;

    /// <summary>Gets a value indicating whether the report shows which edit causes which replacements.</summary>
    internal bool ReplacementCauses { get; init; } = true;

    /// <summary>Gets a value indicating whether a name or ID of another resource opens a preview of that resource.</summary>
    internal bool ResourcePreviews { get; init; } = true;

    /// <summary>Gets a value indicating whether address ranges, durations, schedules and sizes open an explanation.</summary>
    internal bool ValueExplanations { get; init; } = true;
}
