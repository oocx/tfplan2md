using System.Net;
using System.Text.RegularExpressions;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

namespace Oocx.TfPlan2Md.RenderTargets.Bitbucket;

/// <summary>
/// Converts tfplan2md's HTML-enhanced markdown into markdown-only output that Bitbucket comments can render.
/// </summary>
/// <remarks>
/// Bitbucket Cloud PR comments do not support arbitrary HTML, so the renderer removes
/// details/summary containers, converts HTML code/bold tags to markdown, and degrades
/// HTML line breaks to plain text separators.
/// The patterns are compiled at build time. <c>CultureInvariant</c> keeps their case rules independent of the culture of
/// the build machine and equal to the invariant globalization mode the application runs in.
/// </remarks>
internal static partial class BitbucketMarkdownPostProcessor
{
    /// <summary>Finds the start of a collapsible section, because only its summary text is kept.</summary>
    [GeneratedRegex("(?:<br\\s*/?>\\s*)?<details[^>]*>\\s*<summary>(?<summary>.*?)</summary>\\s*(?:<br\\s*/?>)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex DetailsBlockRegex();

    /// <summary>Finds the end of a collapsible section.</summary>
    [GeneratedRegex("</details>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex ClosingDetailsRegex();

    /// <summary>Finds span tags, which only carry styles that Bitbucket does not render.</summary>
    [GeneratedRegex("</?span[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex SpanTagRegex();

    /// <summary>Finds preformatted code blocks. Has to run before <see cref="CodeRegex"/>, which also matches their inner tag.</summary>
    [GeneratedRegex("<pre[^>]*><code[^>]*>(?<content>.*?)</code></pre>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex PreCodeRegex();

    /// <summary>Finds inline code, which markdown can express.</summary>
    [GeneratedRegex("<code[^>]*>(?<content>.*?)</code>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex CodeRegex();

    /// <summary>Finds bold text, which markdown can express.</summary>
    [GeneratedRegex("<b>(?<content>.*?)</b>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex BoldRegex();

    /// <summary>Finds HTML line breaks, which Bitbucket shows as text.</summary>
    [GeneratedRegex("<br\\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex BreakRegex();

    /// <summary>Finds tags that are left because they have no matching counterpart.</summary>
    [GeneratedRegex("</?(details|summary|pre|code|b)[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex ResidualTagRegex();

    /// <summary>Finds the runs of blank lines that removed tags leave behind.</summary>
    [GeneratedRegex("\\n{3,}", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex ExcessBlankLinesRegex();

    /// <summary>
    /// Rewrites HTML-enhanced markdown into Bitbucket-compatible markdown.
    /// </summary>
    /// <param name="markdown">The rendered markdown document.</param>
    /// <returns>Markdown with HTML-only constructs removed or downgraded.</returns>
    public static string Process(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return markdown;
        }

        var normalized = markdown
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Replace("&nbsp;", " ", StringComparison.Ordinal)
            .Replace("&emsp;", "\u2003", StringComparison.Ordinal);

        normalized = SpanTagRegex().Replace(normalized, static _ => string.Empty);
        normalized = DetailsBlockRegex().Replace(normalized, match => $"\n\n{match.Groups["summary"].Value}\n\n");
        normalized = ClosingDetailsRegex().Replace(normalized, static _ => "\n");
        normalized = PreCodeRegex().Replace(normalized, match => RenderFencedCode(NormalizeBlockCode(match.Groups["content"].Value)));
        normalized = CodeRegex().Replace(normalized, match => RenderInlineCode(EscapeTableCell(normalized, match.Index, NormalizeInlineCode(match.Groups["content"].Value))));
        normalized = BoldRegex().Replace(normalized, match => $"**{match.Groups["content"].Value}**");
        normalized = BreakRegex().Replace(normalized, static _ => " / ");
        normalized = ResidualTagRegex().Replace(normalized, static _ => string.Empty);
        normalized = ExcessBlankLinesRegex().Replace(normalized, static _ => "\n\n");

        return normalized.TrimEnd();
    }

    /// <summary>
    /// Normalizes HTML-encoded inline code content into a single markdown-safe line.
    /// </summary>
    /// <param name="content">The HTML code-tag inner content.</param>
    /// <returns>Markdown-safe inline code content.</returns>
    private static string NormalizeInlineCode(string content)
    {
        var normalized = ConvertHtmlToPlainText(content, " / ")
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();

        return normalized;
    }

    /// <summary>
    /// Escapes the pipes of a code span in a table row. A pipe separates cells even inside a code span.
    /// </summary>
    /// <param name="markdown">The document that contains the span.</param>
    /// <param name="index">The position of the span.</param>
    /// <param name="content">The plain text of the span.</param>
    /// <returns>The text to put into the span.</returns>
    private static string EscapeTableCell(string markdown, int index, string content)
    {
        var lineStart = markdown.AsSpan(0, index).LastIndexOf('\n') + 1;
        return markdown[lineStart] == '|' ? MarkdownNormalizer.EscapeTableCell(content) : content;
    }

    /// <summary>
    /// Normalizes HTML-encoded block code content into newline-preserving plain text.
    /// </summary>
    /// <param name="content">The HTML code-tag inner content.</param>
    /// <returns>Plain text block content.</returns>
    private static string NormalizeBlockCode(string content)
    {
        return ConvertHtmlToPlainText(content, "\n").Trim('\n');
    }

    /// <summary>
    /// Converts HTML fragments used in markdown output into plain text.
    /// </summary>
    /// <param name="content">The HTML fragment to simplify.</param>
    /// <param name="lineBreakReplacement">Replacement used for HTML break tags.</param>
    /// <returns>Plain text content.</returns>
    private static string ConvertHtmlToPlainText(string content, string lineBreakReplacement)
    {
        var decoded = WebUtility.HtmlDecode(content);
        var withoutBreaks = BreakRegex().Replace(decoded, _ => lineBreakReplacement);
        return withoutBreaks.Replace("\u00A0", " ", StringComparison.Ordinal);
    }

    /// <summary>
    /// Renders a markdown inline code span using a fence that can contain escaped backticks.
    /// </summary>
    /// <param name="content">Inline content to wrap.</param>
    /// <returns>Markdown inline code span.</returns>
    private static string RenderInlineCode(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return string.Empty;
        }

        var fence = GetInlineCodeFence(content);
        return $"{fence}{content}{fence}";
    }

    /// <summary>
    /// Selects an inline-code fence longer than any backtick run in the content.
    /// </summary>
    /// <param name="content">Inline content to wrap.</param>
    /// <returns>A markdown code-span fence that does not collide with the content.</returns>
    private static string GetInlineCodeFence(string content)
    {
        var longestBacktickRun = 0;
        var currentBacktickRun = 0;

        foreach (var character in content)
        {
            if (character == '`')
            {
                currentBacktickRun++;
                longestBacktickRun = Math.Max(longestBacktickRun, currentBacktickRun);
            }
            else
            {
                currentBacktickRun = 0;
            }
        }

        return new string('`', longestBacktickRun + 1);
    }

    /// <summary>
    /// Renders a fenced code block for multiline content.
    /// </summary>
    /// <param name="content">Block content to render.</param>
    /// <returns>Markdown fenced code block.</returns>
    private static string RenderFencedCode(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return string.Empty;
        }

        return $"```\n{content}\n```";
    }
}
