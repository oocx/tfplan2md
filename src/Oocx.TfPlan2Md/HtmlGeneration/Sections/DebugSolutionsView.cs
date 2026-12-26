using Oocx.TfPlan2Md.Diagnostics;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the common solutions for a principal mapping file that failed to load, as the markdown debug section does.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification.md (§2.4, debug section).</remarks>
internal static class DebugSolutionsView
{
    /// <summary>
    /// Writes the common solutions for a mapping file that failed to load.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="error">The load error, or <c>null</c> when the file loaded.</param>
    internal static void Write(HtmlWriter html, PrincipalLoadError? error)
    {
        if (error is null)
        {
            return;
        }

        var solutions = PrincipalMappingSolutions.For(error.Value);
        html.Element("h4", "Common solutions");
        html.Start("ol");
        foreach (var step in solutions.Steps)
        {
            html.Start("li");
            WriteStepText(html, step.Text);
            if (step.Command is not null)
            {
                html.Start("pre").Start("code").Text(step.Command).End().End();
            }

            html.End();
        }

        html.End();
        if (solutions.ExpectedFormat is not null)
        {
            html.Element("p", "Expected format:");
            html.Start("pre").Start("code").Text(solutions.ExpectedFormat).End().End();
        }
    }

    /// <summary>
    /// Writes a step sentence; text between backticks is code.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The sentence.</param>
    private static void WriteStepText(HtmlWriter html, string text)
    {
        var pieces = text.Split('`');
        for (var index = 0; index < pieces.Length; index++)
        {
            if (index % 2 == 1)
            {
                html.Code(pieces[index]);
            }
            else if (pieces[index].Length > 0)
            {
                html.Text(pieces[index]);
            }
        }
    }
}
