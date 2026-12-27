using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Finds the review notes of one switchable view.
/// </summary>
/// <param name="IsOn">Tells whether the view is on; without the view there are no notes of it.</param>
/// <param name="Find">Finds the notes in the masked review model.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, Review notes).
/// </remarks>
internal sealed record ReviewNoteSource(Func<HtmlViewOptions, bool> IsOn, Func<ReportModel, IEnumerable<ReviewNote>> Find);
