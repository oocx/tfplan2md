using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the checks that failed or could not be evaluated, with links to the resources they belong to.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).</remarks>
internal static class ChecksSection
{
    /// <summary>The id of the heading, which the verdict links to.</summary>
    internal const string HeadingId = "checks-heading";

    /// <summary>
    /// Writes the section when the plan has a failed check.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        if (context.Model.Checks is not { } checks)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "checks").Attribute("aria-labelledby", HeadingId);
        html.Heading(2, HeadingId, CheckReportModel.Heading);
        html.Element("p", checks.Counts);
        html.Start("table", "stacked").Attribute("aria-label", "Failed checks");
        html.Start("thead").Start("tr");
        foreach (var header in new[] { "Check", "Result", "Message" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
        html.Start("tbody");
        foreach (var row in checks.Rows)
        {
            html.Start("tr");
            html.Start("th").Attribute("scope", "row");
            context.WriteResourceAddress(row.Address);
            html.End();
            html.Element("td", row.Result);
            html.Start("td");
            WriteMessages(html, row.Messages);
            html.End();
            html.End();
        }

        html.End().End();
        html.End();
    }

    /// <summary>
    /// Writes the messages of an instance, each on its own lines.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="messages">The messages.</param>
    private static void WriteMessages(HtmlWriter html, IReadOnlyList<string> messages)
    {
        var isFirst = true;
        foreach (var line in messages.SelectMany(message => message.ReplaceLineEndings("\n").Split('\n')))
        {
            if (!isFirst)
            {
                html.Void("br");
            }

            html.Text(line);
            isFirst = false;
        }
    }
}
