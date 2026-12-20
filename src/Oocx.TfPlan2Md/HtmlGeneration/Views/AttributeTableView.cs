using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the attribute table of a resource: one row per attribute, grouped by named element where the plan has
/// name-matched lists, with a tag list for created and destroyed resources.
/// </summary>
/// <remarks>
/// A create, destroy or forget shows one value column; every other action shows before and after. Removed and added
/// values use <c>&lt;del&gt;</c> and <c>&lt;ins&gt;</c>. Large values link to their full view below the table.
/// Related feature: docs/features/146, 163 (complete attribute tables), 010 (unchanged values), 158 (name-matched
/// object lists), 024 (tag badges), docs/features/171-html-output/architecture.md (§3.5.2 markup).
/// </remarks>
internal static class AttributeTableView
{
    /// <summary>
    /// Writes the attribute tables and the tags of a resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="resourceId">The id of the resource's article.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, string resourceId)
    {
        var html = context.Writer;
        var table = new AttributeTableContext(change, resourceId);
        var hasRows = change.AttributeChanges.Count > 0 || change.MergedInlineAttributeChanges.Count > 0;
        if (hasRows)
        {
            StartTable(html, table, "Attributes");
            var tree = change.NamedElements.Count > 0 ? NamedElementTree.Build(change, context.Model.ShowUnchangedValues) : null;
            if (tree is not null)
            {
                NamedRowsView.WriteTreeItems(html, table, tree.Items, depth: 0);
                NamedRowsView.WriteRowsMissingFromTree(html, table, tree);
            }
            else
            {
                AttributeRowView.WriteRows(html, table, change.AttributeChanges.Where(row => !table.IsTag(row)));
            }

            AttributeRowView.WriteRows(html, table, change.MergedInlineAttributeChanges);
            html.End().End();
        }
        else if (change.Action is not (TerraformActions.Create or TerraformActions.Delete) && change.ChildResourceGroups.Count == 0 && change.MergedChildResources.Count == 0)
        {
            html.Element("p", "No attribute changes.");
        }

        if (change.SecondaryAttributeChanges.Count > 0)
        {
            StartTable(html, table, "Other settings");
            AttributeRowView.WriteRows(html, table, change.SecondaryAttributeChanges);
            html.End().End();
        }

        TagsView.Write(html, table);
    }

    /// <summary>
    /// Opens a table and its body, and writes the caption and the header row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="caption">The caption.</param>
    private static void StartTable(HtmlWriter html, AttributeTableContext table, string caption)
    {
        html.Start("table", "attr-table").Attribute("data-sides", table.TwoSided ? "2" : "1");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        html.Start("th").Attribute("scope", "col").Text("Attribute").End();
        if (table.TwoSided)
        {
            html.Start("th").Attribute("scope", "col").Text("Before").End();
            html.Start("th").Attribute("scope", "col").Text("After").End();
        }
        else
        {
            html.Start("th").Attribute("scope", "col").Text("Value").End();
        }

        html.End().End();
        html.Start("tbody");
    }
}
