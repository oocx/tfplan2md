using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the change counts of a navigator module entry, most severe action first.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.5 navigator with change counts).
/// </remarks>
internal static class NavigatorCounts
{
    /// <summary>
    /// Writes the change counts of a module as icon and number per action.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="changes">The module's resources.</param>
    internal static void Write(HtmlWriter html, IReadOnlyList<ResourceChangeModel> changes)
    {
        var counts = changes
            .GroupBy(change => change.Action, StringComparer.Ordinal)
            .Select(group => (Action: group.Key, Count: group.Count()))
            .OrderBy(entry => ActionOrder(entry.Action))
            .ToList();
        html.Start("span");
        foreach (var (action, count) in counts)
        {
            html.Start("span").Attribute("data-action", action).Attribute("title", ActionLabels.Word(action));
            html.Text(ActionLabels.Icon(action).Length == 0 ? "⏺️" : ActionLabels.Icon(action)).Text("\u00A0").Count(count);
            html.End();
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
        TerraformActions.Update => 2,
        TerraformActions.Create => 3,
        TerraformActions.Forget => 4,
        _ => 5,
    };
}
