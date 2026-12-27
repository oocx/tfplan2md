using System.Text;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Prepares names and descriptions of networks for a report.
/// Related feature: docs/features/171-html-output/specification-network-names.md.
/// </summary>
internal static class NetworkText
{
    /// <summary>
    /// Makes one line of a text: a name with a line break or an invisible control character would change the report around it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or <c>null</c> if nothing is left.</returns>
    internal static string? OneLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var line = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            var isSpace = char.IsWhiteSpace(character) || char.IsControl(character) || char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format;
            if (!isSpace)
            {
                line.Append(character);
            }
            else if (line.Length > 0 && line[^1] != ' ')
            {
                line.Append(' ');
            }
        }

        var result = line.ToString().TrimEnd();
        return result.Length == 0 ? null : result;
    }
}
