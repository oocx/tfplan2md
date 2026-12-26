namespace Oocx.TfPlan2Md.Providers;

/// <summary>
/// Represents a Terraform provider that contributes knowledge about its resource types to the switchable views of the
/// HTML report.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md.
/// </remarks>
internal interface IHtmlInsightProvider
{
    /// <summary>
    /// Creates the explainers of the provider's own kinds of values.
    /// </summary>
    /// <returns>The explainers.</returns>
    IEnumerable<HtmlGeneration.Explanations.IValueExplainer> CreateValueExplainers() => [];

    /// <summary>
    /// Creates the role assignments and members of the provider's resource types, which the previews of identities and
    /// groups list.
    /// </summary>
    /// <returns>The relations.</returns>
    IEnumerable<HtmlGeneration.Previews.PreviewRelation> CreatePreviewRelations() => [];

    /// <summary>
    /// Creates the sources of the review notes that the provider's views add to cards.
    /// </summary>
    /// <returns>The sources.</returns>
    IEnumerable<HtmlGeneration.ReviewNoteSource> CreateReviewNoteSources() => [];

    /// <summary>
    /// Creates the writers of the provider's own sections, which stand before the resource changes.
    /// </summary>
    /// <returns>The writers; each writes nothing if its view is off or has nothing to show.</returns>
    IEnumerable<Action<HtmlGeneration.HtmlReportContext>> CreateSections() => [];
}
