using Oocx.TfPlan2Md.Reporting.Diff;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the lines of a large value's diff into its <c>&lt;code&gt;</c> element, in the one structure that both diff
/// layouts use.
/// </summary>
/// <remarks>
/// Unchanged lines are <c>&lt;span&gt;</c>s. Each run of changed lines is a <c>&lt;span data-hunk&gt;</c> holding its
/// <c>&lt;del&gt;</c> and <c>&lt;ins&gt;</c> lines; the n-th removed line is paired with the n-th added line, and the
/// words they do not share are in <c>&lt;mark&gt;</c>. The stylesheet stacks the lines (inline) or lays each hunk out
/// in two columns (side by side). Each line ends with its own line break inside its element, so copied text keeps the
/// lines and the hunk's grid has no white-space text between its lines.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 diff layouts), architecture.md (§3.5.1).
/// </remarks>
internal static class DiffLinesView
{
    /// <summary>
    /// Writes the lines: unchanged lines one by one, each run of changed lines as one hunk.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="lines">The diff lines.</param>
    internal static void Write(HtmlWriter html, List<DiffLine> lines)
    {
        var index = 0;
        while (index < lines.Count)
        {
            if (lines[index].Change == LineChange.Unchanged)
            {
                html.Start("span").Text(lines[index].Text + "\n").End();
                index++;
                continue;
            }

            var end = index;
            while (end < lines.Count && lines[end].Change != LineChange.Unchanged)
            {
                end++;
            }

            WriteHunk(html, lines.GetRange(index, end - index));
            index = end;
        }
    }

    /// <summary>
    /// Writes a run of changed lines. The n-th removed line is paired with the n-th added line, and the words that
    /// differ between them are highlighted.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="hunk">The changed lines, in diff order.</param>
    private static void WriteHunk(HtmlWriter html, List<DiffLine> hunk)
    {
        var removed = hunk.Where(line => line.Change == LineChange.Removed).Select(line => line.Text).ToList();
        var added = hunk.Where(line => line.Change == LineChange.Added).Select(line => line.Text).ToList();

        // Each pair is compared once; the comparison gives both sides.
        var comparisons = Enumerable.Range(0, Math.Min(removed.Count, added.Count))
            .Select(index => WordDiff.Compare(removed[index], added[index]))
            .ToList();
        html.Start("span").Attribute("data-hunk");
        var removedIndex = 0;
        var addedIndex = 0;
        foreach (var line in hunk)
        {
            var isRemoved = line.Change == LineChange.Removed;
            var pairIndex = isRemoved ? removedIndex++ : addedIndex++;
            var comparison = pairIndex < comparisons.Count ? comparisons[pairIndex] : null;
            html.Start(isRemoved ? "del" : "ins");
            WriteWords(html, line.Text, isRemoved ? comparison?.Removed : comparison?.Added);
            html.Text("\n").End();
        }

        html.End();
    }

    /// <summary>
    /// Writes a changed line, with the words that its partner line does not share in <c>&lt;mark&gt;</c>.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="line">The line.</param>
    /// <param name="tokens">The line's side of the comparison with its partner, or <c>null</c> to write it plain.</param>
    private static void WriteWords(HtmlWriter html, string line, TokenLine? tokens)
    {
        if (tokens is null)
        {
            html.Text(line);
            return;
        }

        var (parts, shared) = (tokens.Tokens, tokens.Shared);
        var index = 0;
        while (index < parts.Length)
        {
            var end = index;
            while (end < parts.Length && shared[end] == shared[index])
            {
                end++;
            }

            var text = string.Concat(parts[index..end]);
            if (shared[index])
            {
                html.Text(text);
            }
            else
            {
                html.Start("mark").Text(text).End();
            }

            index = end;
        }
    }
}
