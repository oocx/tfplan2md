using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzApi.Html;

/// <summary>
/// Writes an AzAPI payload: one table of properties, in which rows with a shared path sit below one heading row with that
/// path, then one table per list of simple objects, then the large values.
/// </summary>
/// <remarks>
/// A path reads from its end: the property name stands out and the path before it is muted, so
/// <c>siteConfig.cors.supportCredentials</c> is found by its last word. There is at most one level of heading rows.
/// Related features: docs/features/028-azapi-resource-template, 034-azapi-attribute-grouping,
/// docs/features/171-html-output/architecture.md (§3.3, §3.5.2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes the payload model with the shared row, list table and large value views (docs/features/171-html-output/).")]
internal static class AzApiPayloadHtmlView
{
    /// <summary>
    /// Writes a payload.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="heading">Its heading.</param>
    /// <param name="hasOtherSection">Whether another section shows a part of the payload, so a payload without other
    /// changes needs no text.</param>
    internal static void Write(HtmlReportContext context, AzApiPayload payload, string heading, bool hasOtherSection)
    {
        var html = context.Writer;
        if (payload.State != AzApiPayloadState.Shown)
        {
            if (EmptyText(payload, hasOtherSection) is { } text)
            {
                html.Start("p").Start("strong").Text(heading).End().Text(" — " + text).End();
            }

            return;
        }

        var change = payload.Change;
        var table = new AttributeTableContext(change, context);
        html.Start("section", "payload").Attribute("aria-label", heading + " of " + change.Address);
        html.Start("p").Element("strong", heading).End();
        if (payload.Groups.Count > 0)
        {
            WriteGroups(html, table, payload.Groups, heading);
        }

        foreach (var list in payload.Tables)
        {
            // The caption also names the scroll region, so it says which payload the list is in.
            ElementTableView.Write(
                context,
                change,
                list.Table,
                string.Equals(payload.Attribute, "body", StringComparison.Ordinal) ? list.Path : payload.Attribute + " " + list.Path,
                list.ByName ? "name" : "Index",
                nameAttribute: list.ByName ? "name" : "index");
        }

        foreach (var row in payload.LargeRows.Where(row => !table.IsMasked(row)))
        {
            LargeValueView.Write(context, change, row);
        }

        html.End();
    }

    /// <summary>
    /// Returns the text of a payload without rows.
    /// </summary>
    /// <param name="payload">The payload.</param>
    /// <param name="hasOtherSection">Whether another section shows a part of the payload.</param>
    /// <returns>The text, or <c>null</c> to write nothing.</returns>
    private static string? EmptyText(AzApiPayload payload, bool hasOtherSection)
    {
        if (hasOtherSection)
        {
            return null;
        }

        return payload.State switch
        {
            AzApiPayloadState.Empty => "empty",
            AzApiPayloadState.Unchanged => "no changes",
            _ => string.Equals(payload.Attribute, "body", StringComparison.Ordinal) ? "empty" : null,
        };
    }

    /// <summary>
    /// Writes the property table. Each group with a path is a row group of its own, headed by its path.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="groups">The groups.</param>
    /// <param name="heading">The payload's heading, which names the table.</param>
    private static void WriteGroups(HtmlWriter html, AttributeTableContext table, IReadOnlyList<AzApiPayloadGroup> groups, string heading)
    {
        html.Start("table", "attr-table").Attribute("data-sides", table.TwoSided ? "2" : "1").Attribute("aria-label", heading);
        html.Start("thead").Start("tr");
        foreach (var header in table.TwoSided ? new[] { "Property", "Before", "After" } : ["Property", "Value"])
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
        foreach (var group in groups)
        {
            html.Start("tbody");
            if (group.Path is { } path)
            {
                html.Start("tr").Attribute("data-element", "group").Start("th").Attribute("scope", "rowgroup").Attribute("colspan", table.TwoSided ? "3" : "2");
                WritePath(html, path);
                html.End().End();
            }

            foreach (var row in group.Rows)
            {
                AttributeRowView.WriteRow(html, table, row.Row, row.Path, group.Path is null ? 0 : 1, writer => WritePath(writer, row.Path));
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes a path: its last property and the keys of list objects stand out, the properties before them are muted. The
    /// path may break after each property.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="path">The path.</param>
    private static void WritePath(HtmlWriter html, string path)
    {
        var segments = Segments(path);
        var leaf = segments.FindLastIndex(segment => !segment.StartsWith('['));
        var muted = false;
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            var isParent = index < leaf && !segment.StartsWith('[');
            if (isParent && !muted)
            {
                html.Start("span");
            }
            else if (!isParent && muted)
            {
                html.End();
            }

            muted = isParent;
            html.Text(segment);
            if (segment.EndsWith('.'))
            {
                html.Void("wbr");
            }
        }
    }

    /// <summary>
    /// Splits a path into properties with their trailing dot, and the indexes and keys of lists.
    /// </summary>
    /// <param name="path">The path, such as <c>siteConfig.metadata["STACK"].value</c>.</param>
    /// <returns>The segments: <c>siteConfig.</c>, <c>metadata</c>, <c>["STACK"].</c>, <c>value</c>.</returns>
    private static List<string> Segments(string path)
    {
        var segments = new List<string>();
        var start = 0;
        var index = 0;
        while (index < path.Length)
        {
            if (path[index] == '[' && AzApiPayloadBuilder.End(path, index) is var end and > 0)
            {
                if (index > start)
                {
                    segments.Add(path[start..index]);
                }

                start = index;
                index = end < path.Length && path[end] == '.' ? end + 1 : end;
                segments.Add(path[start..index]);
                start = index;
                continue;
            }

            index++;
            if (path[index - 1] == '.')
            {
                segments.Add(path[start..index]);
                start = index;
            }
        }

        if (start < path.Length)
        {
            segments.Add(path[start..]);
        }

        return segments;
    }
}
