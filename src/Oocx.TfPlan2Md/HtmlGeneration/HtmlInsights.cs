using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.HtmlGeneration.Previews;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// The switchable views of a report together with what the providers contribute to them.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md.
/// </remarks>
/// <param name="Options">Which views the report shows.</param>
/// <param name="Explainers">The kinds of values to explain; empty when that view is off.</param>
/// <param name="Relations">The role assignments and members that resource previews list.</param>
/// <param name="ReviewNotes">The sources of review notes of the views that are on.</param>
internal sealed record HtmlInsights(
    HtmlViewOptions Options,
    IReadOnlyList<IValueExplainer> Explainers,
    IReadOnlyList<PreviewRelation> Relations,
    IReadOnlyList<ReviewNoteSource> ReviewNotes)
{
    /// <summary>Gets the insights of a report without any switchable view.</summary>
    internal static HtmlInsights None { get; } = new(
        new HtmlViewOptions
        {
            ChangeMap = false,
            SameChanges = false,
            ReplacementCauses = false,
            NetworkMap = false,
            ConditionalAccessFlow = false,
            LifecycleTimeline = false,
            ResourcePreviews = false,
            ValueExplanations = false,
        },
        [],
        [],
        []);

    /// <summary>Gets the insights with every view on, without knowledge of any provider.</summary>
    internal static HtmlInsights Default { get; } = Create(new HtmlViewOptions(), [], [], []);

    /// <summary>
    /// Combines the options with the explainers of the HTML report itself and of the providers.
    /// </summary>
    /// <param name="options">The switchable views.</param>
    /// <param name="explainers">The providers' explainers.</param>
    /// <param name="relations">The providers' role assignments and members.</param>
    /// <param name="reviewNotes">The providers' sources of review notes.</param>
    /// <returns>The insights.</returns>
    internal static HtmlInsights Create(
        HtmlViewOptions options,
        IEnumerable<IValueExplainer> explainers,
        IEnumerable<PreviewRelation> relations,
        IEnumerable<ReviewNoteSource> reviewNotes)
        => new(
            options,
            options.ValueExplanations ? [new Ipv4RangeExplainer(), new DurationExplainer(), .. explainers] : [],
            relations.ToList(),
            reviewNotes.Where(source => source.IsOn(options)).ToList());
}
