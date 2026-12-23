using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Provides centralized sensitivity detection for Terraform plan attribute paths.
/// </summary>
/// <remarks>
/// Extracted from <c>ReportModelBuilder.ResourceChanges</c> to enable direct unit testing and
/// reuse across provider-specific renderers (e.g., AzApi body rendering).
/// Terraform marks sensitive values via <c>before_sensitive</c> / <c>after_sensitive</c> metadata
/// which is flattened into key-value dictionaries by <see cref="JsonFlattener"/>.
/// Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
/// </remarks>
internal static class SensitivityHelper
{
    /// <summary>
    /// Returns which sides of a row are hidden. Each side follows its own mark; a side without a value follows the other one,
    /// so that a row with one value looks the same on both sides.
    /// </summary>
    /// <param name="beforeMarked">Whether the before state marks the value.</param>
    /// <param name="afterMarked">Whether the after state marks the value.</param>
    /// <param name="hasBefore">Whether there is a value before the change.</param>
    /// <param name="hasAfter">Whether there is a value after the change.</param>
    /// <returns>Whether the before and the after side are hidden.</returns>
    internal static (bool Before, bool After) HiddenSides(bool beforeMarked, bool afterMarked, bool hasBefore, bool hasAfter)
        => (beforeMarked || (afterMarked && !hasBefore), afterMarked || (beforeMarked && !hasAfter));

    /// <summary>
    /// Checks if a structured attribute path is marked as sensitive on either side (including ancestors and root).
    /// </summary>
    /// <param name="beforePath">The structured before-side path, or <c>null</c>.</param>
    /// <param name="afterPath">The structured after-side path, or <c>null</c>.</param>
    /// <param name="beforeSensitive">Flattened sensitivity dictionary from before state.</param>
    /// <param name="afterSensitive">Flattened sensitivity dictionary from after state.</param>
    /// <returns><c>true</c> if either side marks its path, any ancestor, or the whole resource sensitive.</returns>
    internal static bool IsSensitiveAttribute(
        AttributePath? beforePath,
        AttributePath? afterPath,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive)
    {
        if (IsRootSensitive(beforeSensitive) || IsRootSensitive(afterSensitive))
        {
            return true;
        }

        return (beforePath is not null && IsMarked(beforePath, beforeSensitive))
            || (afterPath is not null && IsMarked(afterPath, afterSensitive));
    }

    /// <summary>
    /// Checks if an attribute is marked as sensitive by examining the attribute path and all parent paths.
    /// </summary>
    /// <param name="key">The attribute path (e.g., "variable[0].secret_value").</param>
    /// <param name="beforeSensitive">Dictionary of sensitive attributes from before state.</param>
    /// <param name="afterSensitive">Dictionary of sensitive attributes from after state.</param>
    /// <returns>True if the attribute or any parent path is marked sensitive.</returns>
    /// <remarks>
    /// Terraform marks entire arrays/objects as sensitive in the plan JSON. This method checks hierarchically:
    /// - For "variable[0].secret_value", checks: "variable[0].secret_value", "variable[0]", "variable"
    /// - For "repository[0].secrets[1].value", checks all parent paths up to the root
    /// This prevents sensitive data disclosure when Terraform marks a parent container as sensitive.
    /// Related issue: docs/issues/093-sensitive-attribute-disclosure/analysis.md.
    /// </remarks>
    internal static bool IsSensitiveAttribute(
        string key,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive)
    {
        // Check root boolean sensitivity first: when Terraform marks the entire resource
        // as sensitive, the flattened dictionary contains {"": "true"}.
        if ((beforeSensitive.TryGetValue("", out var rootBefore) && rootBefore == "true")
            || (afterSensitive.TryGetValue("", out var rootAfter) && rootAfter == "true"))
        {
            return true;
        }

        // Check all hierarchical paths (key itself, then parent paths)
        foreach (var pathToCheck in GetHierarchicalPaths(key))
        {
            if ((beforeSensitive.TryGetValue(pathToCheck, out var bv) && bv == "true")
                || (afterSensitive.TryGetValue(pathToCheck, out var av) && av == "true"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks each side's sensitivity map with that side's own indexed path. Used for rows of name-matched lists, whose
    /// elements may sit at different indices on each side. A <c>null</c> path means the value does not exist on that
    /// side, so that side's map is not consulted (apart from root sensitivity).
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 4).
    /// </summary>
    /// <param name="beforeKey">The indexed before-side path, or <c>null</c>.</param>
    /// <param name="afterKey">The indexed after-side path, or <c>null</c>.</param>
    /// <param name="beforeSensitive">Dictionary of sensitive attributes from before state.</param>
    /// <param name="afterSensitive">Dictionary of sensitive attributes from after state.</param>
    /// <returns>True if either side marks its path, a parent path, or the whole resource as sensitive.</returns>
    internal static bool IsSensitiveAttribute(
        string? beforeKey,
        string? afterKey,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive)
    {
        if ((beforeSensitive.TryGetValue("", out var rootBefore) && rootBefore == "true")
            || (afterSensitive.TryGetValue("", out var rootAfter) && rootAfter == "true"))
        {
            return true;
        }

        return (beforeKey is not null && IsMarked(beforeKey, beforeSensitive))
            || (afterKey is not null && IsMarked(afterKey, afterSensitive));
    }

    /// <summary>
    /// Checks whether <paramref name="path"/> or any descendant beneath it is marked sensitive in a single side's
    /// structured sensitivity map.
    /// </summary>
    /// <param name="path">The structured attribute or element path on one side.</param>
    /// <param name="sensitivity">The flattened sensitivity dictionary for that side.</param>
    /// <returns><c>true</c> if <paramref name="path"/> itself or any descendant path is marked sensitive.</returns>
    internal static bool HasPathOrDescendantSensitivity(
        AttributePath path,
        IReadOnlyDictionary<AttributePath, string?> sensitivity)
        => sensitivity.Any(entry => entry.Value == "true" && entry.Key.StartsWith(path));

    /// <summary>
    /// Checks whether <paramref name="path"/> or any descendant beneath it (dotted child or indexed element)
    /// is marked sensitive in a single side's flattened sensitivity map.
    /// </summary>
    /// <param name="path">The indexed attribute or element path on one side.</param>
    /// <param name="sensitivity">The flattened sensitivity dictionary for that side.</param>
    /// <returns><c>true</c> if <paramref name="path"/> itself or any descendant path is marked sensitive.</returns>
    internal static bool HasPathOrDescendantSensitivity(string path, Dictionary<string, string?> sensitivity)
    {
        if (sensitivity.TryGetValue(path, out var exact) && exact == "true")
        {
            return true;
        }

        var dotPrefix = path + ".";
        var indexPrefix = path + "[";
        foreach (var entry in sensitivity)
        {
            if (entry.Value == "true"
                && (entry.Key.StartsWith(dotPrefix, StringComparison.Ordinal)
                    || entry.Key.StartsWith(indexPrefix, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether the root sensitivity marker (<see cref="AttributePath.Empty"/>) is true.
    /// </summary>
    /// <param name="sensitivity">The flattened sensitivity dictionary.</param>
    /// <returns><c>true</c> if the whole resource is marked sensitive; otherwise <c>false</c>.</returns>
    internal static bool IsRootSensitive(IReadOnlyDictionary<AttributePath, string?> sensitivity)
        => sensitivity.TryGetValue(AttributePath.Empty, out var rootValue) && rootValue == "true";

    /// <summary>
    /// Checks whether <paramref name="path"/> or any ancestor segment is marked sensitive in <paramref name="sensitivity"/>.
    /// </summary>
    private static bool IsMarked(AttributePath path, IReadOnlyDictionary<AttributePath, string?> sensitivity)
        => path.GetAncestors().Any(ancestor => sensitivity.TryGetValue(ancestor, out var value) && value == "true");

    /// <summary>
    /// Checks whether <paramref name="key"/> or any of its parent segments is marked sensitive in <paramref name="sensitivity"/>.
    /// </summary>
    /// <param name="key">The indexed attribute path on one side.</param>
    /// <param name="sensitivity">The flattened sensitivity dictionary for that side.</param>
    /// <returns><c>true</c> if the path or any ancestor is marked sensitive.</returns>
    private static bool IsMarked(string key, Dictionary<string, string?> sensitivity)
        => GetHierarchicalPaths(key).Any(path => sensitivity.TryGetValue(path, out var value) && value == "true");

    /// <summary>
    /// Generates all hierarchical paths for a given attribute key to support parent-level sensitivity checking.
    /// </summary>
    /// <param name="key">The attribute path (e.g., "variable[0].secret_value").</param>
    /// <returns>An enumerable of unique paths from most specific to least specific.</returns>
    /// <remarks>
    /// Walks every segment delimiter (dotted names, single or multi-dimensional <c>[n]</c> indices, and quoted
    /// <c>["..."]</c> segments) from right to left so nested arrays such as <c>input[0][0]</c>,
    /// <c>obj.input[0][0]</c>, and <c>a[0][0].b</c> emit all intermediate levels, and unmatched <c>]</c> characters in
    /// literal keys never cause out-of-range slicing.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Findings 1 and 2).
    /// </remarks>
    internal static IEnumerable<string> GetHierarchicalPaths(string key)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        yield return key;
        seen.Add(key);

        var boundaries = CollectAncestorBoundaries(key);
        for (var index = boundaries.Count - 1; index >= 0; index--)
        {
            var candidate = key[..boundaries[index]];
            if (seen.Add(candidate))
            {
                yield return candidate;
            }
        }
    }

    /// <summary>
    /// Collects ascending string lengths representing parent path prefixes inside <paramref name="key"/>.
    /// </summary>
    private static List<int> CollectAncestorBoundaries(string key)
    {
        var boundaries = new List<int>();
        var position = 0;

        while (position < key.Length)
        {
            var character = key[position];
            if (character == '.')
            {
                if (position > 0)
                {
                    boundaries.Add(position);
                }

                position++;
                continue;
            }

            if (character == '[' && TrySkipBracketToken(key, position, out var nextPosition))
            {
                if (position > 0)
                {
                    boundaries.Add(position);
                }

                position = nextPosition;
                continue;
            }

            position++;
        }

        return boundaries;
    }

    /// <summary>
    /// Checks whether <paramref name="position"/> starts a well-formed quoted key (<c>["..."]</c>) or numeric index
    /// (<c>[n]</c>), advancing <paramref name="nextPosition"/> past the closing <c>]</c>.
    /// </summary>
    private static bool TrySkipBracketToken(string key, int position, out int nextPosition)
    {
        nextPosition = position;
        if (position + 1 >= key.Length)
        {
            return false;
        }

        if (key[position + 1] == '"')
        {
            var cursor = position + 2;
            while (cursor < key.Length && key[cursor] != '"')
            {
                cursor += key[cursor] == '\\' ? 2 : 1;
            }

            if (cursor + 1 >= key.Length || key[cursor] != '"' || key[cursor + 1] != ']')
            {
                return false;
            }

            nextPosition = cursor + 2;
            return true;
        }

        var indexCursor = position + 1;
        while (indexCursor < key.Length && char.IsDigit(key[indexCursor]))
        {
            indexCursor++;
        }

        if (indexCursor == position + 1 || indexCursor >= key.Length || key[indexCursor] != ']')
        {
            return false;
        }

        nextPosition = indexCursor + 1;
        return true;
    }
}
