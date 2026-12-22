using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Finds the list elements of two states that belong together, for <see cref="SensitiveMarkSharing"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveListPairing
{
    /// <summary>
    /// Pairs the elements of two lists. Elements belong together when they have the same name or the same content;
    /// remaining unnamed elements belong together when they have the same index, which is how the report compares them.
    /// </summary>
    /// <param name="leftElements">The elements of one list.</param>
    /// <param name="rightElements">The elements of the other list.</param>
    /// <returns>The pairs, in the order in which marks have to be shared.</returns>
    internal static List<(SensitiveListElement Left, SensitiveListElement Right)> Pair(
        List<SensitiveListElement> leftElements,
        List<SensitiveListElement> rightElements)
    {
        var rightByIdentity = rightElements.ToLookup(element => element.Identity, System.StringComparer.Ordinal);
        var pairs = leftElements
            .GroupBy(element => element.Identity, System.StringComparer.Ordinal)
            .SelectMany(same => PairSameIdentity([.. same], [.. rightByIdentity[same.Key]]))
            .ToList();
        var matched = pairs.SelectMany(pair => new[] { pair.Left, pair.Right }).ToHashSet();
        var rightByIndex = rightElements.Where(element => !element.IsNamed && !matched.Contains(element)).ToDictionary(element => element.Index);
        pairs.AddRange(leftElements
            .Where(element => !element.IsNamed && !matched.Contains(element) && rightByIndex.ContainsKey(element.Index))
            .Select(element => (element, rightByIndex[element.Index])));
        return pairs;
    }

    /// <summary>
    /// Pairs the elements that have the same identity. Several elements of one list can have the same identity; those
    /// that also have the same marks are paired first, so a public element is not hidden because an equal one is secret.
    /// </summary>
    private static List<(SensitiveListElement Left, SensitiveListElement Right)> PairSameIdentity(
        List<SensitiveListElement> left,
        List<SensitiveListElement> right)
    {
        var pairs = new List<(SensitiveListElement Left, SensitiveListElement Right)>();
        foreach (var element in left.ToList())
        {
            if (right.Find(other => other.Marks.HasSameMarks(element.Marks)) is { } same)
            {
                pairs.Add((element, same));
                left.Remove(element);
                right.Remove(same);
            }
        }

        // Which of the others belong together is unknown, so a mark on any of them has to reach all of them. Every
        // element is therefore paired with the first one of the other list, the left elements before and after the right.
        if (left.Count > 0 && right.Count > 0)
        {
            var first = left.ConvertAll(element => (element, right[0]));
            pairs.AddRange(first);
            pairs.AddRange(right.Select(element => (left[0], element)));
            pairs.AddRange(first);
        }

        return pairs;
    }
}
