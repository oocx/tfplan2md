using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders the section with the checks that failed or could not be evaluated.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).</remarks>
internal static class ChecksSectionRenderer
{
    /// <summary>
    /// Adds the section when the plan has a failed check.
    /// </summary>
    /// <param name="writer">The report writer.</param>
    /// <param name="checks">The check results, or <c>null</c>.</param>
    internal static void Render(MarkdownWriter writer, CheckReportModel? checks)
    {
        if (checks is null)
        {
            return;
        }

        writer.Heading(CheckReportModel.Heading, 2);
        writer.BlankLine();
        writer.Paragraph(checks.Counts);
        writer.BlankLine();
        writer.Raw("| Check | Result | Message |\n");
        writer.Raw("| ----- | ------ | ------- |\n");
        foreach (var row in checks.Rows)
        {
            writer.TableRow([
                MarkdownHelpers.FormatCodeLiteral(row.Address),
                row.Result,
                string.Join("<br/>", row.Messages.Select(MarkdownHelpers.EscapeMarkdownText)),
            ]);
        }

        writer.BlankLine();
    }
}
