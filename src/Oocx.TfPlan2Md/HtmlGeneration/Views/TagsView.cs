using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the tags of a created, destroyed or forgotten resource as a list of <c>key: value</c> badges.
/// </summary>
/// <remarks>
/// Related feature: docs/features/024-visual-report-enhancements (tag badges).
/// </remarks>
internal static class TagsView
{
    /// <summary>
    /// Writes the tags of a created, destroyed or forgotten resource as a list of <c>key: value</c> badges.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    internal static void Write(HtmlWriter html, AttributeTableContext table)
    {
        var tags = table.Change.AttributeChanges.Where(table.IsTag).ToList();
        if (tags.Count == 0)
        {
            return;
        }

        html.Start("ul", "tags").Attribute("aria-label", "Tags");
        foreach (var tag in tags)
        {
            var value = table.Change.Action is TerraformActions.Delete or TerraformActions.Forget ? tag.Before : tag.After;
            var masked = table.IsMasked(tag);
            if (masked)
            {
                value = string.IsNullOrEmpty(value) ? value : CollectionElementText.SensitivePlaceholder;
            }

            var text = TagKey(tag.Name) + ": " + (value ?? string.Empty);
            html.Start("li").StartCode(text);
            if (masked)
            {
                html.Attribute("data-kind", "sensitive");
            }

            html.Text(text).End().End();
        }

        html.End();
    }

    /// <summary>
    /// Returns the key of a tag row: <c>env</c> for <c>tags.env</c> and <c>a b</c> for <c>tags["a b"]</c>.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>The tag key.</returns>
    private static string TagKey(string name)
        => name.StartsWith("tags[\"", StringComparison.Ordinal) && name.EndsWith("\"]", StringComparison.Ordinal)
            ? name[6..^2]
            : name["tags.".Length..];
}
