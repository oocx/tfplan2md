using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// A warning that a view adds to the card of a resource, such as two subnets that overlap. It states a fact that follows
/// from the plan and gives no advice.
/// </summary>
/// <param name="Resource">The resource.</param>
/// <param name="Parts">The sentence.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, Review notes).
/// </remarks>
internal sealed record ReviewNote(ResourceChangeModel Resource, IReadOnlyList<DisplayPart> Parts);
