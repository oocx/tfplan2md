using System.Globalization;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the findings mark of a navigator entry or module: the number of findings, marked with the highest severity.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </remarks>
internal static class NavigatorFindings
{
    /// <summary>
    /// Writes the mark, or nothing when there are no findings. The stylesheet draws the severity's symbol.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="findings">The findings.</param>
    internal static void Write(HtmlWriter html, IReadOnlyCollection<CodeAnalysisFindingModel> findings)
    {
        if (findings.Count == 0)
        {
            return;
        }

        var severities = findings
            .GroupBy(finding => finding.SeverityRank)
            .OrderByDescending(group => group.Key)
            .Select(group => (Name: group.First().Severity.ToLowerInvariant(), Count: group.Count()))
            .ToList();
        html.Start("b").Attribute("data-severity", severities[0].Name);
        html.Attribute("title", "Findings: " + string.Join(", ", severities.Select(entry => entry.Count.ToString(CultureInfo.InvariantCulture) + " " + entry.Name)));
        html.Count(findings.Count).End();
    }

    /// <summary>
    /// Lists the findings of a module's resources, each one once: a merged child shares its findings with its parent.
    /// </summary>
    /// <param name="changes">The module's resources, merged children included.</param>
    /// <returns>The findings.</returns>
    internal static IReadOnlyCollection<CodeAnalysisFindingModel> Distinct(IEnumerable<ResourceChangeModel> changes)
        => changes.SelectMany(change => change.CodeAnalysisFindings)
            .ToHashSet<CodeAnalysisFindingModel>(ReferenceEqualityComparer.Instance);
}
