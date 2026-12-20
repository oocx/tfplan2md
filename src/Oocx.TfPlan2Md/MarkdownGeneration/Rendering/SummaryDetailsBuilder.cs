using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Picks the details of a resource's summary line: from its renderer when the renderer builds the line while it renders,
/// otherwise from the line in the model.
/// </summary>
internal static class SummaryDetailsBuilder
{
    /// <summary>
    /// Returns the details of the summary line after the resource name, as summary HTML.
    /// </summary>
    /// <param name="renderers">The resource renderers, or <c>null</c>.</param>
    /// <param name="change">The resource.</param>
    /// <param name="values">The value formatters of the run.</param>
    /// <param name="icons">The icon providers of the run.</param>
    /// <returns>The details, or <c>null</c> when the line has none.</returns>
    internal static string? Build(ResourceRendererRegistry? renderers, ResourceChangeModel change, ValueFormatterRegistry values, IconProviderRegistry? icons)
        => renderers?.GetRenderer(change.Type) is ISummaryDetailsSource source
            ? source.BuildSummaryDetails(change, values, icons)
            : Helpers.ResourceSummaryHtmlBuilder.BuildDetailsHtml(change);
}
