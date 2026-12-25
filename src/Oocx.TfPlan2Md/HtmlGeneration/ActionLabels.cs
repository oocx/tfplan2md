using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// The icon and the word for each Terraform action. The icons mean the same as in the markdown report, and the word
/// always comes with them, so colour and icon are never the only signal (R11).
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2 tokens), specification.md (R11).
/// </remarks>
internal static class ActionLabels
{
    /// <summary>
    /// Returns the icon of an action.
    /// </summary>
    /// <param name="action">The action, such as <c>create</c>.</param>
    /// <returns>The icon, or an empty string for no change.</returns>
    internal static string Icon(string action) => action switch
    {
        TerraformActions.Create => ActionIcons.Add,
        TerraformActions.Update => ActionIcons.Update,
        TerraformActions.Replace => ActionIcons.Replace,
        TerraformActions.ReplaceKeep => ActionIcons.Forget,
        TerraformActions.Delete => ActionIcons.Delete,
        TerraformActions.Forget => ActionIcons.Forget,
        "read" => "📖",
        _ => string.Empty,
    };

    /// <summary>
    /// Returns the word for an action, as the summary table names it.
    /// </summary>
    /// <param name="action">The action, such as <c>create</c>.</param>
    /// <returns>The word.</returns>
    internal static string Word(string action) => action switch
    {
        TerraformActions.Create => "Add",
        TerraformActions.Update => "Change",
        TerraformActions.Replace => "Replace",
        TerraformActions.ReplaceKeep => "Replace, keep old",
        TerraformActions.Delete => "Destroy",
        TerraformActions.Forget => "Forget",
        "read" => "Read",
        _ => "No change",
    };

    /// <summary>
    /// Returns the icon and the word together, separated by a non-breaking space.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The label.</returns>
    internal static string Label(string action)
    {
        var icon = Icon(action);
        return icon.Length == 0 ? Word(action) : icon + "\u00A0" + Word(action);
    }
}
