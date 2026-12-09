using System;
using System.Collections.Generic;
using System.Linq;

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
    /// Checks whether <paramref name="key"/> or any of its parent segments is marked sensitive in <paramref name="sensitivity"/>.
    /// </summary>
    /// <param name="key">The indexed attribute path on one side.</param>
    /// <param name="sensitivity">The flattened sensitivity dictionary for that side.</param>
    /// <returns><c>true</c> if the path or any ancestor is marked sensitive.</returns>
    private static bool IsMarked(string key, Dictionary<string, string?> sensitivity)
        => GetHierarchicalPaths(key).Any(path => sensitivity.TryGetValue(path, out var value) && value == "true");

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
    /// Returns the flattened paths that either sensitivity structure marks with <c>true</c>; the empty path means the
    /// whole resource. Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
    /// </summary>
    /// <param name="beforeSensitive">The <c>before_sensitive</c> structure.</param>
    /// <param name="afterSensitive">The <c>after_sensitive</c> structure.</param>
    /// <returns>The distinct sensitive paths.</returns>
    internal static IReadOnlyList<string> GetSensitivePaths(object? beforeSensitive, object? afterSensitive)
        => JsonFlattener.ConvertToFlatDictionary(beforeSensitive)
            .Concat(JsonFlattener.ConvertToFlatDictionary(afterSensitive))
            .Where(entry => entry.Value == "true")
            .Select(entry => entry.Key)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Checks whether any sensitive path lies outside the given top-level attributes; the whole-resource path always does.
    /// </summary>
    /// <param name="sensitivePaths">Paths from <see cref="GetSensitivePaths"/>.</param>
    /// <param name="exceptAttributes">Top-level attributes to ignore.</param>
    /// <returns><c>true</c> when a sensitive path is not at or below one of <paramref name="exceptAttributes"/>.</returns>
    internal static bool HasSensitivePathOutside(IReadOnlyList<string> sensitivePaths, IReadOnlyList<string> exceptAttributes)
        => sensitivePaths.Any(path => !exceptAttributes.Any(attribute => IsAtOrBelow(path, attribute)));

    /// <summary>
    /// Checks whether a top-level attribute, one of its descendants or the whole resource is sensitive.
    /// </summary>
    /// <param name="sensitivePaths">Paths from <see cref="GetSensitivePaths"/>.</param>
    /// <param name="attribute">The top-level attribute name.</param>
    /// <returns><c>true</c> when a sensitive path covers <paramref name="attribute"/>.</returns>
    internal static bool HasSensitivePathUnder(IReadOnlyList<string> sensitivePaths, string attribute)
        => sensitivePaths.Any(path => path.Length == 0 || IsAtOrBelow(path, attribute));

    /// <summary>
    /// Checks whether a flattened path is the top-level attribute itself or lies beneath it.
    /// </summary>
    /// <param name="path">The flattened path.</param>
    /// <param name="attribute">The top-level attribute name.</param>
    /// <returns><c>true</c> when <paramref name="path"/> is <paramref name="attribute"/> or one of its descendants.</returns>
    private static bool IsAtOrBelow(string path, string attribute)
        => path.Equals(attribute, StringComparison.Ordinal)
           || path.StartsWith(attribute + ".", StringComparison.Ordinal)
           || path.StartsWith(attribute + "[", StringComparison.Ordinal);

    /// <summary>
    /// Generates all hierarchical paths for a given attribute key to support parent-level sensitivity checking.
    /// </summary>
    /// <param name="key">The attribute path (e.g., "variable[0].secret_value").</param>
    /// <returns>An enumerable of unique paths from most specific to least specific, though strict ordering
    /// within a level is not guaranteed for intermediate paths.</returns>
    /// <remarks>
    /// Examples:
    /// - Input: "variable[0].secret_value" → Output: ["variable[0].secret_value", "variable[0]", "variable"].
    /// - Input: "a[0].b[1]" → Output: ["a[0].b[1]", "a[0].b", "a[0]", "a"].
    /// - Input: "secrets[0]" → Output: ["secrets[0]", "secrets"].
    /// - Input: "simple_attr" → Output: ["simple_attr"].
    /// All paths are unique — no duplicates are yielded even for deeply nested indexed keys.
    /// Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
    /// </remarks>
    internal static IEnumerable<string> GetHierarchicalPaths(string key)
    {
        var seen = new HashSet<string>();

        // Always check the key itself first
        yield return key;
        seen.Add(key);

        // Split by '.' to get path segments
        var parts = key.Split('.');

        // For each parent level (from most specific to least specific)
        for (var i = parts.Length - 1; i > 0; i--)
        {
            var parentPath = string.Join('.', parts.Take(i));

            // If the last removed segment had an array index, also yield the parent path
            // with that segment but without the index. For example, when processing
            // "a[0].b[1]" and removing "b[1]", we first yield "a[0].b" (strip index from
            // the removed segment and append to parent), then yield "a[0]" (the parent itself).
            var removedSegment = parts[i];
            if (removedSegment.Contains('['))
            {
                var segmentBase = removedSegment[..removedSegment.IndexOf('[')];
                var pathWithBase = $"{parentPath}.{segmentBase}";
                if (seen.Add(pathWithBase))
                {
                    yield return pathWithBase;
                }
            }

            // If the parent path ends with an array-indexed segment (e.g., "a[0]"),
            // also check without the index (e.g., "a"). Only strip when the path ends
            // with ']' to avoid incorrectly stripping indices from middle segments.
            if (parentPath.EndsWith(']'))
            {
                var arrayName = parentPath[..parentPath.LastIndexOf('[', StringComparison.Ordinal)];
                if (seen.Add(arrayName))
                {
                    yield return arrayName;
                }
            }

            if (seen.Add(parentPath))
            {
                yield return parentPath;
            }
        }

        // Handle top-level array keys without dots (e.g., "secrets[0]" → "secrets")
        // The loop above only runs when parts.Length > 1, so single-segment array keys
        // need this additional check.
        if (parts.Length == 1 && key.Contains('['))
        {
            var baseName = key[..key.IndexOf('[')];
            if (seen.Add(baseName))
            {
                yield return baseName;
            }
        }
    }
}
