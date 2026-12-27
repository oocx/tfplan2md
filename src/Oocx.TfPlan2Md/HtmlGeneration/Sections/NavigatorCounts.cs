using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the change counts and the findings of a navigator module entry, most severe action first.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.5 navigator with change counts).
/// </remarks>
internal static class NavigatorCounts
{
    /// <summary>
    /// Writes the number of changes per action, the findings mark, and the mix of actions as a bar. The stylesheet draws the
    /// action symbols, and it sizes the bar's parts from <c>data-n</c>, because the report's CSP allows no inline style.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="changes">The module's resources, merged children included.</param>
    /// <param name="findings">The findings of these resources.</param>
    internal static void Write(HtmlWriter html, IReadOnlyList<ResourceChangeModel> changes, IReadOnlyCollection<CodeAnalysisFindingModel> findings)
    {
        var counts = changes
            .GroupBy(change => change.Action, StringComparer.Ordinal)
            .Select(group => (Action: group.Key, Count: group.Count()))
            .OrderBy(entry => ActionOrder(entry.Action))
            .ToList();
        html.Start("span", "counts");
        foreach (var (action, count) in counts)
        {
            html.Start("span").Attribute("data-action", action).Attribute("title", ActionLabels.Word(action)).Count(count).End();
        }

        html.End();
        NavigatorFindings.Write(html, findings);
        html.Start("span", "mix").Attribute("aria-hidden", "true");
        foreach (var (action, count) in counts)
        {
            html.Start("i").Attribute("data-action", action).Attribute("data-n", HtmlWriterExtensions.Number(count)).End();
        }

        html.End();
    }

    /// <summary>
    /// Returns the display order of an action: the riskiest first.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The sort key.</returns>
    private static int ActionOrder(string action) => action switch
    {
        TerraformActions.Delete => 0,
        TerraformActions.Replace => 1,
        TerraformActions.ReplaceKeep => 2,
        TerraformActions.Update => 3,
        TerraformActions.Create => 4,
        TerraformActions.Forget => 5,
        _ => 6,
    };
}
