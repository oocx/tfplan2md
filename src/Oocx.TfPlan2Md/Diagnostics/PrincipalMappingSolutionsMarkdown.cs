using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.Diagnostics;

/// <summary>
/// Writes the common solutions for a principal mapping file that failed to load as markdown.
/// </summary>
internal static class PrincipalMappingSolutionsMarkdown
{
    /// <summary>
    /// Appends the common solutions for a principal mapping file that failed to load.
    /// </summary>
    /// <param name="sb">The output.</param>
    /// <param name="errorType">The load error, or <c>null</c> when the file loaded.</param>
    internal static void Append(StringBuilder sb, PrincipalLoadError? errorType)
    {
        if (!errorType.HasValue)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("**Common Solutions:**");
        var solutions = PrincipalMappingSolutions.For(errorType.Value);
        for (var index = 0; index < solutions.Steps.Count; index++)
        {
            var step = solutions.Steps[index];
            sb.Append((index + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").AppendLine(step.Text);
            if (step.Command is not null)
            {
                sb.AppendLine("   ```bash");
                foreach (var line in step.Command.Split('\n'))
                {
                    sb.Append("   ").AppendLine(line);
                }

                sb.AppendLine("   ```");
            }
        }

        if (solutions.ExpectedFormat is not null)
        {
            sb.AppendLine();
            sb.AppendLine("**Expected Format:**");
            sb.AppendLine("```json");
            sb.AppendLine(solutions.ExpectedFormat);
            sb.AppendLine("```");
        }
    }
}
