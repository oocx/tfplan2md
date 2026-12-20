using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the markers after an attribute name: the attribute forces replacement, or a finding names it.
/// </summary>
/// <remarks>
/// Related feature: docs/features/011 (replacement reasons), 056 (attribute finding indicator).
/// </remarks>
internal static class AttributeMarkers
{
    /// <summary>
    /// Writes the markers of a row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The attribute row.</param>
    internal static void Write(HtmlWriter html, ResourceChangeModel change, AttributeChangeModel row)
    {
        if (change.ReplacePaths is { Count: > 0 } paths
            && paths.Any(path => string.Equals(ResourceNotes.FormatPath(path), row.SourcePath, StringComparison.Ordinal)))
        {
            html.Text(" ").Element("small", "♻️\u00A0forces replacement");
        }

        var findings = change.CodeAnalysisFindings
            .Where(finding => string.Equals(finding.AttributePath, row.SourcePath, StringComparison.Ordinal))
            .ToList();
        if (findings.Count > 0)
        {
            var worst = findings.MinBy(finding => finding.SeverityRank)!;
            html.Text(" ").Element("small", $"{worst.SeverityIcon}\u00A0{worst.Severity}");
        }
    }
}
