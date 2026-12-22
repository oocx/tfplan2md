using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// One text or number of a state, for <see cref="SensitiveMarkSharing"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
/// <param name="Key">The attribute path without indices, and the value.</param>
/// <param name="Marks">The marks of the value.</param>
/// <param name="IsSensitive">Whether the value or anything around it is marked.</param>
internal sealed record SensitiveLeaf((string Path, string Value) Key, SensitiveMarkNode Marks, bool IsSensitive)
{
    /// <summary>
    /// Marks all occurrences of a value when it occurs in both states and one occurrence is sensitive.
    /// </summary>
    /// <param name="left">The occurrences in one state.</param>
    /// <param name="right">The occurrences in the other state.</param>
    internal static void MarkAll(IEnumerable<SensitiveLeaf> left, IEnumerable<SensitiveLeaf> right)
    {
        var arrived = right.ToList();
        var leaves = left.Concat(arrived).ToList();
        if (arrived.Count > 0 && leaves.Exists(leaf => leaf.IsSensitive))
        {
            leaves.ForEach(leaf => leaf.Marks.Mark());
        }
    }
}
