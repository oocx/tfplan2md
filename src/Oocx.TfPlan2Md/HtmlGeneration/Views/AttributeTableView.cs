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
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "The generic attribute table: rows, named elements, provider claims, tags and secondary rows (docs/features/171-html-output/).")]
internal static class AttributeTableView
{
    /// <summary>
    /// Writes the attribute tables and the tags of a resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="view">The parts of the resource's provider view, whose claimed rows are left out; <c>null</c> for none.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes every generic part of the attribute table.")]
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, HtmlResourceViewParts? view = null)
    {
        var html = context.Writer;
        var table = view is null ? new AttributeTableContext(change, context) : new AttributeTableContext(change, context) { Claimed = view.Claimed, RowDisplay = view.RowDisplay };
        var rows = view is null ? change.AttributeChanges : change.AttributeChanges.Where(row => !view.Claimed.Contains(row)).ToList();
        rows = Ordered(rows, view?.RowOrder);
        var elements = view is null ? change.NamedElements : ElementsWithRows(change.NamedElements, rows);
        var inlineRows = view is null ? change.MergedInlineAttributeChanges : change.MergedInlineAttributeChanges.Where(row => !view.Claimed.Contains(row)).ToList();
        if (inlineRows.Count > 0 || rows.Any(row => !table.IsTag(row)))
        {
            StartTable(html, table, caption: null);
            var tree = elements.Count > 0 ? NamedElementTree.Build(rows, elements, context.Model.ShowUnchangedValues) : null;
            if (tree is not null)
            {
                NamedRowsView.WriteTree(html, table, tree);
            }
            else
            {
                AttributeRowView.WriteRows(html, table, rows.Where(row => !table.IsTag(row)));
            }

            AttributeRowView.WriteRows(html, table, inlineRows);
            html.End().End();
        }
        else if (view is not { WriteBeforeTable: not null } and not { WriteAfterTable: not null } && rows.Count == 0 && ExpectsRows(change))
        {
            html.Element("p", change.Action is TerraformActions.Create or TerraformActions.Delete ? "No attributes." : "No attribute changes.");
        }

        WriteOtherSettings(html, table, view);
        TagsView.Write(html, table);
    }

    /// <summary>
    /// Writes the settings the report set aside from the diff that no provider view shows.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="view">The provider view's parts, or <c>null</c>.</param>
    private static void WriteOtherSettings(HtmlWriter html, AttributeTableContext table, HtmlResourceViewParts? view)
    {
        var secondary = table.Change.SecondaryAttributeChanges.Where(row => view?.Claimed.Contains(row) != true).ToList();
        if (secondary.Count > 0)
        {
            StartTable(html, table, "Other settings");
            AttributeRowView.WriteRows(html, table, secondary);
            html.End().End();
        }
    }

    /// <summary>
    /// Returns whether a resource without attribute rows needs a note, so its card is not empty: no child resource
    /// explains the change.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns><c>true</c> to write the note.</returns>
    private static bool ExpectsRows(ResourceChangeModel change)
        => change.ChildResourceGroups.Count == 0 && change.MergedChildResources.Count == 0;

    /// <summary>
    /// Returns the named elements that still hold a row once a provider view took its rows: the elements of the rows and
    /// the elements around them. An element whose rows the view wrote would otherwise remain as an empty group.
    /// </summary>
    /// <param name="elements">The named elements of the resource.</param>
    /// <param name="rows">The rows left for the generic table.</param>
    /// <returns>The elements to keep.</returns>
    private static List<NamedElementModel> ElementsWithRows(IReadOnlyList<NamedElementModel> elements, IReadOnlyList<AttributeChangeModel> rows)
    {
        var byPath = elements.ToDictionary(element => element.Path, StringComparer.Ordinal);
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in rows.Select(row => row.ElementPath).OfType<string>())
        {
            var current = path;
            while (current is not null && byPath.TryGetValue(current, out var element) && keep.Add(current))
            {
                current = element.ParentPath;
            }
        }

        return elements.Where(element => keep.Contains(element.Path)).ToList();
    }

    /// <summary>
    /// Opens a table and its body, and writes the caption and the header row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="caption">The caption, or <c>null</c> for the main table, whose place in the card says what it is.</param>
    private static void StartTable(HtmlWriter html, AttributeTableContext table, string? caption)
    {
        html.Start("table", "attr-table").Attribute("data-sides", table.TwoSided ? "2" : "1");
        if (caption is null)
        {
            html.Attribute("aria-label", "Attributes");
        }
        else
        {
            html.Element("caption", caption);
        }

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

    /// <summary>
    /// Returns the rows with the attributes a resource view names first, in its order; the others keep the plan order.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="order">The attributes to show first, or <c>null</c> for the plan order.</param>
    /// <returns>The ordered rows.</returns>
    private static IReadOnlyList<AttributeChangeModel> Ordered(IReadOnlyList<AttributeChangeModel> rows, IReadOnlyList<string>? order)
        => order is null ? rows : [.. rows.OrderBy(row => order.Contains(row.Name, StringComparer.Ordinal) ? order.TakeWhile(name => !string.Equals(name, row.Name, StringComparison.Ordinal)).Count() : order.Count)];
}
