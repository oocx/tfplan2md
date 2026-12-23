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
    /// Pairs the elements of two lists. Elements belong together when they have the same name or the same content, or when
    /// only the name differs. Remaining unnamed elements are paired by index, which is how the report compares them.
    /// </summary>
    /// <param name="leftElements">The elements of one list.</param>
    /// <param name="rightElements">The elements of the other list.</param>
    /// <param name="ambiguous">
    /// Groups of elements whose marks differ and of which nothing says which ones belong together.
    /// </param>
    /// <returns>The pairs, in the order in which marks have to be shared.</returns>
    internal static List<(SensitiveListElement Left, SensitiveListElement Right)> Pair(
        List<SensitiveListElement> leftElements,
        List<SensitiveListElement> rightElements,
        out List<List<SensitiveListElement>> ambiguous)
    {
        ambiguous = [];
        var pairs = new List<(SensitiveListElement Left, SensitiveListElement Right)>();
        var left = leftElements.ToList();
        var right = rightElements.ToList();
        AddPairs(left, right, element => element.Identity, pairs, ambiguous);

        // Names that differ only in case belong together when no exact match exists, as Azure DevOps treats them.
        AddPairs(left, right, element => element.IsNamed ? element.Identity.ToUpperInvariant() : null, pairs, ambiguous);
        AddPairs(left, right, element => element.IsNamed ? element.ContentWithoutName() : null, pairs, ambiguous);

        left.RemoveAll(element => element.IsNamed);
        right.RemoveAll(element => element.IsNamed);
        var rightByIndex = right.ToDictionary(element => element.Index);
        pairs.AddRange(left.Where(element => rightByIndex.ContainsKey(element.Index)).Select(element => (element, rightByIndex[element.Index])));
        if (left.Count > 0 && right.Count > 0 && !HaveSameMarks(left, right))
        {
            ambiguous.Add([.. left, .. right]);
        }

        return pairs;
    }

    /// <summary>
    /// Pairs the elements that have the same key and removes them from the lists. Elements without a key are left alone.
    /// </summary>
    private static void AddPairs(
        List<SensitiveListElement> left,
        List<SensitiveListElement> right,
        System.Func<SensitiveListElement, string?> keyOf,
        List<(SensitiveListElement Left, SensitiveListElement Right)> pairs,
        List<List<SensitiveListElement>> ambiguous)
    {
        var matched = new HashSet<SensitiveListElement>();
        var rightByKey = right.Where(element => keyOf(element) is not null).ToLookup(keyOf, System.StringComparer.Ordinal);
        foreach (var same in left.Where(element => keyOf(element) is not null).GroupBy(keyOf, System.StringComparer.Ordinal))
        {
            List<SensitiveListElement> sameLeft = [.. same];
            List<SensitiveListElement> sameRight = [.. rightByKey[same.Key]];
            if (sameRight.Count == 0)
            {
                continue;
            }

            matched.UnionWith(sameLeft);
            matched.UnionWith(sameRight);
            if (sameLeft.Count > 1 || sameRight.Count > 1)
            {
                // With a different number of elements, one of them can be a copy of the secret one, so content decides nothing.
                if (sameLeft.Count == sameRight.Count)
                {
                    PairEqual(sameLeft, sameRight, element => $"{element.ContentWithoutName()}\n{element.Marks.Signature()}", pairs);
                    PairEqual(sameLeft, sameRight, element => element.ContentWithoutName(), pairs);
                }

                PairEqual(sameLeft, sameRight, element => element.Marks.Signature(), pairs);
            }

            if (sameLeft.Count == 1 && sameRight.Count == 1)
            {
                pairs.Add((sameLeft[0], sameRight[0]));
            }
            else if (sameLeft.Count > 0 && sameRight.Count > 0)
            {
                ambiguous.Add([.. sameLeft, .. sameRight]);
            }
        }

        left.RemoveAll(matched.Contains);
        right.RemoveAll(matched.Contains);
    }

    /// <summary>
    /// Pairs elements with the same name that also have an equal property, such as the content or the marks, and removes them
    /// from the lists, so a public element is not hidden because another one with its name is secret.
    /// </summary>
    private static void PairEqual(
        List<SensitiveListElement> left,
        List<SensitiveListElement> right,
        System.Func<SensitiveListElement, string> keyOf,
        List<(SensitiveListElement Left, SensitiveListElement Right)> pairs)
    {
        var rightByKey = right.GroupBy(keyOf, System.StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new Queue<SensitiveListElement>(group), System.StringComparer.Ordinal);
        var paired = new HashSet<SensitiveListElement>();
        foreach (var element in left)
        {
            if (rightByKey.TryGetValue(keyOf(element), out var candidates) && candidates.TryDequeue(out var other))
            {
                pairs.Add((element, other));
                paired.Add(element);
                paired.Add(other);
            }
        }

        left.RemoveAll(paired.Contains);
        right.RemoveAll(paired.Contains);
    }

    /// <summary>
    /// Returns whether both lists have the same marks, in any order. Terraform then marked the elements where they are now.
    /// </summary>
    private static bool HaveSameMarks(List<SensitiveListElement> left, List<SensitiveListElement> right)
        => left.Select(element => element.Marks.Signature()).Order(System.StringComparer.Ordinal)
            .SequenceEqual(right.Select(element => element.Marks.Signature()).Order(System.StringComparer.Ordinal), System.StringComparer.Ordinal);
}
