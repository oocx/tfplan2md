using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Cleans up the markdown text that <see cref="MarkdownWriter"/> has accumulated.
/// </summary>
/// <remarks>
/// All patterns are compiled at build time and all replacements are functions: a pattern or a replacement text that is
/// parsed at run time would link the regex parser into the native binary.
/// Related decision: docs/adr-015-size-sensitive-framework-features.md.
/// </remarks>
internal static partial class MarkdownNormalizer
{
    /// <summary>
    /// Normalizes line endings, tables, headings and blank lines.
    /// </summary>
    /// <param name="markdown">Raw markdown text.</param>
    /// <returns>Normalized markdown text with trailing newline.</returns>
    internal static string Normalize(string markdown)
    {
        markdown = markdown
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

        markdown = BlankLineInTableRegex().Replace(markdown, static _ => "\n");
        markdown = IndentedTableRowRegex().Replace(markdown, static match => $"\n{match.Groups[1].Value}");
        return NormalizeHeadingSpacing(markdown);
    }

    /// <summary>
    /// Escapes table cell text for markdown table output.
    /// Only matches pipes that are not already preceded by a backslash to avoid double-escaping
    /// values that were already escaped for markdown output.
    /// </summary>
    /// <param name="cell">Cell text to escape.</param>
    /// <returns>Escaped cell text.</returns>
    internal static string EscapeTableCell(string cell)
    {
        return UnescapedPipeRegex().Replace(cell, static _ => @"\|");
    }

    /// <summary>
    /// Normalizes heading and blank-line spacing for markdown output.
    /// </summary>
    /// <param name="markdown">Raw markdown text.</param>
    /// <returns>Normalized markdown text with trailing newline.</returns>
    private static string NormalizeHeadingSpacing(string markdown)
    {
        markdown = MultipleBlankLinesRegex().Replace(markdown, static _ => "\n\n");
        markdown = BlankLineBeforeHeadingRegex().Replace(markdown, static match => $"{match.Groups[1].Value}\n\n{match.Groups[2].Value}");
        markdown = BlankLineAfterHeadingRegex().Replace(markdown, static match => $"{match.Groups[1].Value}\n\n");

        markdown = markdown.TrimEnd();
        return $"{markdown}\n";
    }

    /// <summary>Regex to collapse blank lines between table rows.</summary>
    [GeneratedRegex(@"(?<=^[ \t]*\|[^\n]*)\n\s*\n(?=[ \t]*\|)", RegexOptions.Multiline, 2000)]
    private static partial Regex BlankLineInTableRegex();

    /// <summary>Regex to remove indentation from table rows.</summary>
    [GeneratedRegex(@"\n[ \t]+(\|)", RegexOptions.None, 1000)]
    private static partial Regex IndentedTableRowRegex();

    /// <summary>Regex to collapse runs of multiple blank lines.</summary>
    [GeneratedRegex(@"\n([ \t]*\n){2,}", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex MultipleBlankLinesRegex();

    /// <summary>Regex to ensure a blank line before headings.</summary>
    [GeneratedRegex(@"([^\n])\n(#{1,6}\s)", RegexOptions.None, 1000)]
    private static partial Regex BlankLineBeforeHeadingRegex();

    /// <summary>Regex to ensure a blank line after headings.</summary>
    [GeneratedRegex(@"(#{1,6}\s.+)\n(?!\n)", RegexOptions.None, 1000)]
    private static partial Regex BlankLineAfterHeadingRegex();

    /// <summary>Regex to match only unescaped pipe characters (not preceded by backslash).</summary>
    [GeneratedRegex(@"(?<!\\)\|", RegexOptions.None, 1000)]
    private static partial Regex UnescapedPipeRegex();
}
