using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// A resource renderer that builds its summary line while it renders, so the line is not in the model; it gives the
/// line's details to the HTML report as well.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification.md (§2.4, provider summary lines).</remarks>
internal interface ISummaryDetailsSource
{
    /// <summary>
    /// Returns the details of the summary line after the resource name.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="values">The value formatters of the run.</param>
    /// <param name="icons">The icon providers of the run.</param>
    /// <returns>The details, or <c>null</c> when the line has none.</returns>
    DisplayValue? BuildSummaryDetails(ResourceChangeModel change, ValueFormatterRegistry values, IconProviderRegistry? icons);
}

