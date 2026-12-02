using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// A path at which both plan sides hold a collection of primitive values (or one side is null or absent).
/// </summary>
/// <param name="Path">The flattened attribute path, for example <c>rule[0].prefixes</c>.</param>
/// <param name="Before">The before-side value, or <c>null</c> when the path is absent.</param>
/// <param name="After">The after-side value, or <c>null</c> when the path is absent.</param>
internal sealed record DetectedCollection(string Path, JsonElement? Before, JsonElement? After)
{
    /// <summary>
    /// Gets the indexed before-side path, or <c>null</c> when the containing named element does not exist before.
    /// Equals <see cref="Path"/> when no name-matched list is involved.
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
    /// </summary>
    public string? BeforePath { get; init; } = Path;

    /// <summary>
    /// Gets the indexed after-side path, or <c>null</c> when the containing named element does not exist after.
    /// </summary>
    public string? AfterPath { get; init; } = Path;
}

/// <summary>
/// Detects primitive collections in plan state and builds element lists for them.
/// Related feature: docs/features/148-compact-collection-diffs/architecture.md (section 2).
/// </summary>
internal static class PrimitiveCollectionDiffer
{
    /// <summary>
    /// Walks <paramref name="before"/> and <paramref name="after"/> in parallel and records each path where a collection
    /// of primitives (possibly empty) sits on at least one side and the other side is an array, null or absent.
    /// A single object or array element on either side disqualifies the path, which then keeps indexed rows.
    /// </summary>
    /// <param name="before">The raw before state, usually a <see cref="JsonElement"/>.</param>
    /// <param name="after">The raw after state, usually a <see cref="JsonElement"/>.</param>
    /// <param name="alignment">
    /// Optional name-matched list alignment. Qualifying lists are walked by name, so collections inside moved elements
    /// compare the right elements and are keyed by name-keyed paths (docs/features/158-name-matched-object-lists/design.md).
    /// </param>
    /// <returns>The detected collections keyed by their flattened path.</returns>
    internal static Dictionary<string, DetectedCollection> Detect(object? before, object? after, NamedListAlignment? alignment = null)
    {
        var detected = new Dictionary<string, DetectedCollection>(StringComparer.Ordinal);
        new Walker(detected, alignment).Visit(string.Empty, string.Empty, string.Empty, AsElement(before), AsElement(after));
        return detected;
    }

    private static JsonElement? AsElement(object? value) => value is JsonElement element ? element : null;

    /// <summary>
    /// Parallel walk over both sides, tracking the indexed path of each side next to the (possibly name-keyed) path.
    /// </summary>
    [SuppressMessage(
        "Maintainability",
        "CA1506:Avoid excessive class coupling",
        Justification = "Parallel JSON walk that also follows name-matched lists (feature 158); splitting it would scatter one traversal.")]
    private sealed class Walker(Dictionary<string, DetectedCollection> detected, NamedListAlignment? alignment)
    {
        internal void Visit(string path, string? beforePath, string? afterPath, JsonElement? before, JsonElement? after)
        {
            var anyArray = before is { ValueKind: JsonValueKind.Array } || after is { ValueKind: JsonValueKind.Array };
            if (anyArray)
            {
                VisitArrays(path, beforePath, afterPath, before, after);
                return;
            }

            if (IsObjectOrAbsent(before) && IsObjectOrAbsent(after))
            {
                var names = new HashSet<string>(PropertyNames(before), StringComparer.Ordinal);
                names.UnionWith(PropertyNames(after));
                foreach (var name in names)
                {
                    Visit(Join(path, name), beforePath is null ? null : Join(beforePath, name), afterPath is null ? null : Join(afterPath, name), Property(before, name), Property(after, name));
                }
            }
        }

        private void VisitArrays(string path, string? beforePath, string? afterPath, JsonElement? before, JsonElement? after)
        {
            if (path.Length == 0 || !OtherSideAllowsArray(before) || !OtherSideAllowsArray(after))
            {
                return;
            }

            if (alignment is not null && alignment.TryGetPairs(path, out var pairs))
            {
                foreach (var pair in pairs)
                {
                    Visit(pair.KeyedPath, pair.BeforePath, pair.AfterPath, pair.Before, pair.After);
                }

                return;
            }

            var beforeItems = Items(before);
            var afterItems = Items(after);
            if (beforeItems.Concat(afterItems).All(IsPrimitive))
            {
                detected[path] = new DetectedCollection(path, before, after) { BeforePath = beforePath, AfterPath = afterPath };
                return;
            }

            // Not a primitive collection: indexed rows stay, but primitive lists nested in its elements still compact.
            for (var index = 0; index < Math.Max(beforeItems.Count, afterItems.Count); index++)
            {
                // A list of lists keeps indexed rows, so only object elements are searched for nested collections.
                JsonElement? beforeChild = index < beforeItems.Count ? beforeItems[index] : null;
                JsonElement? afterChild = index < afterItems.Count ? afterItems[index] : null;
                if (beforeChild is { ValueKind: JsonValueKind.Array } || afterChild is { ValueKind: JsonValueKind.Array })
                {
                    continue;
                }

                var suffix = string.Create(CultureInfo.InvariantCulture, $"[{index}]");
                Visit(path + suffix, beforeChild is null ? null : beforePath + suffix, afterChild is null ? null : afterPath + suffix, beforeChild, afterChild);
            }
        }

        private static string Join(string prefix, string name) => prefix.Length == 0 ? name : $"{prefix}.{name}";

        private static bool OtherSideAllowsArray(JsonElement? side)
            => side is null or { ValueKind: JsonValueKind.Array or JsonValueKind.Null };

        private static bool IsObjectOrAbsent(JsonElement? side)
            => side is null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null };

        private static bool IsPrimitive(JsonElement element)
            => element.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array);

        private static List<JsonElement> Items(JsonElement? side)
            => side is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToList() : [];

        private static IEnumerable<string> PropertyNames(JsonElement? side)
            => side is { ValueKind: JsonValueKind.Object } obj ? obj.EnumerateObject().Select(p => p.Name) : [];

        private static JsonElement? Property(JsonElement? side, string name)
            => side is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;
    }
}
