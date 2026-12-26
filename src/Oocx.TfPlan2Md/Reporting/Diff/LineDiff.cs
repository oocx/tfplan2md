namespace Oocx.TfPlan2Md.Reporting.Diff;

/// <summary>
/// Matching index pairs of two sequences, as found by the longest common subsequence.
/// </summary>
/// <param name="BeforeIndex">Index in the original sequence.</param>
/// <param name="AfterIndex">Index in the updated sequence.</param>
internal readonly record struct LcsPair(int BeforeIndex, int AfterIndex);

/// <summary>How one line of a line diff changed.</summary>
internal enum LineChange
{
    /// <summary>The line is in both values.</summary>
    Unchanged,

    /// <summary>The line is only in the value before the change.</summary>
    Removed,

    /// <summary>The line is only in the value after the change.</summary>
    Added,
}

/// <summary>One line of a line diff.</summary>
/// <param name="Change">How the line changed.</param>
/// <param name="Text">The line text.</param>
internal readonly record struct DiffLine(LineChange Change, string Text);

/// <summary>
/// The format-neutral line diff both renderers use for large values: a longest-common-subsequence match of whole lines.
/// </summary>
/// <remarks>
/// Moved out of the markdown helpers so the HTML report diffs large values exactly like the markdown report.
/// Related feature: docs/features/013-large-value-inline-diff, docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class LineDiff
{
    /// <summary>
    /// The largest LCS matrix computed; larger inputs are treated as having no common lines, so a huge value cannot use
    /// unbounded memory.
    /// </summary>
    internal const long MaxMatrixCells = 10_000_000;

    /// <summary>
    /// Diffs two values line by line.
    /// </summary>
    /// <param name="before">The lines before the change.</param>
    /// <param name="after">The lines after the change.</param>
    /// <returns>The lines in display order: removed lines before added lines at each change.</returns>
    internal static List<DiffLine> Compute(string[] before, string[] after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var result = new List<DiffLine>();
        var beforeIndex = 0;
        var afterIndex = 0;
        foreach (var pair in ComputeLcsPairs(before, after))
        {
            for (; beforeIndex < pair.BeforeIndex; beforeIndex++)
            {
                result.Add(new DiffLine(LineChange.Removed, before[beforeIndex]));
            }

            for (; afterIndex < pair.AfterIndex; afterIndex++)
            {
                result.Add(new DiffLine(LineChange.Added, after[afterIndex]));
            }

            result.Add(new DiffLine(LineChange.Unchanged, before[pair.BeforeIndex]));
            beforeIndex++;
            afterIndex++;
        }

        for (; beforeIndex < before.Length; beforeIndex++)
        {
            result.Add(new DiffLine(LineChange.Removed, before[beforeIndex]));
        }

        for (; afterIndex < after.Length; afterIndex++)
        {
            result.Add(new DiffLine(LineChange.Added, after[afterIndex]));
        }

        return result;
    }

    /// <summary>
    /// Computes the longest common subsequence of two line sequences.
    /// </summary>
    /// <param name="before">The original sequence.</param>
    /// <param name="after">The updated sequence.</param>
    /// <returns>The matching index pairs in order, or none when the matrix would exceed <see cref="MaxMatrixCells"/>.</returns>
    internal static List<LcsPair> ComputeLcsPairs(string[] before, string[] after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var m = before.Length;
        var n = after.Length;

        if ((long)m * n > MaxMatrixCells)
        {
            return [];
        }

        var lengths = new int[m + 1, n + 1];

        for (var i = m - 1; i >= 0; i--)
        {
            for (var j = n - 1; j >= 0; j--)
            {
                if (string.Equals(before[i], after[j], StringComparison.Ordinal))
                {
                    lengths[i, j] = lengths[i + 1, j + 1] + 1;
                }
                else
                {
                    lengths[i, j] = Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
                }
            }
        }

        var pairs = new List<LcsPair>();
        var x = 0;
        var y = 0;
        while (x < m && y < n)
        {
            if (string.Equals(before[x], after[y], StringComparison.Ordinal))
            {
                pairs.Add(new LcsPair(x, y));
                x++;
                y++;
            }
            else if (lengths[x + 1, y] >= lengths[x, y + 1])
            {
                x++;
            }
            else
            {
                y++;
            }
        }

        return pairs;
    }
}
