using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Sensitivity reading and masked-entry tokenization for compact primitive collection rows of
/// <see cref="ResourceChangeStage"/>. Masked values are replaced by opaque tokens here, before any element text or
/// comparison key leaves this file.
/// Related feature: docs/features/148-compact-collection-diffs/architecture.md (section 5a).
/// </summary>
internal sealed partial class ResourceChangeStage
{
    /// <summary>
    /// The sensitivity of one collection: whether it is marked as a whole, whether anything in it is marked, and the
    /// entry indices each side marks.
    /// </summary>
    private sealed record CollectionSensitivity(bool WholeBefore, bool WholeAfter, HashSet<int> BeforeMarks, HashSet<int> AfterMarks)
    {
        /// <summary>Gets a value indicating whether both sides are marked as a whole.</summary>
        public bool Whole => WholeBefore && WholeAfter;

        /// <summary>Gets a value indicating whether anything in the collection is marked.</summary>
        public bool Any => WholeBefore || WholeAfter || BeforeMarks.Count > 0 || AfterMarks.Count > 0;
    }

    /// <summary>
    /// Reads the sensitivity of a collection. A mark beneath the path that is not a plain entry index cannot be
    /// mapped to one entry, so the whole collection is then treated as sensitive rather than risking that a marked
    /// value is shown.
    /// </summary>
    /// <param name="collection">The detected collection.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <returns>The resolved collection sensitivity flags and per-side entry indices.</returns>
    /// <remarks>
    /// Each side's map is read with that side's indexed path, because an element of a name-matched list may sit at
    /// different indices on each side (docs/features/158-name-matched-object-lists/design.md, section 4). A <c>null</c>
    /// path means the collection does not exist on that side.
    /// </remarks>
    private static CollectionSensitivity ReadSensitivity(
        DetectedCollection collection,
        Dictionary<AttributePath, string?> beforeSensitive,
        Dictionary<AttributePath, string?> afterSensitive)
    {
        var (beforePath, afterPath) = (collection.BeforePath, collection.AfterPath);
        var beforeMarks = beforePath is null ? [] : ReadEntryMarks(beforePath, beforeSensitive);
        var afterMarks = afterPath is null ? [] : ReadEntryMarks(afterPath, afterSensitive);
        var beforeCount = CountEntries(collection.Before);
        var afterCount = CountEntries(collection.After);
        var hidden = SensitivityHelper.HiddenSides(
            beforeMarks is null || SensitivityHelper.IsSensitiveAttribute(beforePath, null, beforeSensitive, NoMarks),
            afterMarks is null || SensitivityHelper.IsSensitiveAttribute(null, afterPath, NoMarks, afterSensitive),
            collection.Before is { ValueKind: JsonValueKind.Array },
            collection.After is { ValueKind: JsonValueKind.Array });
        return new CollectionSensitivity(
            hidden.Before,
            hidden.After,
            hidden.Before ? [.. Enumerable.Range(0, beforeCount)] : beforeMarks!,
            hidden.After ? [.. Enumerable.Range(0, afterCount)] : afterMarks!);
    }

    /// <summary>
    /// Replaces the side that is sensitive as a whole by one placeholder. The other side stays visible.
    /// </summary>
    private static void MaskWholeSide(
        bool maskEntries,
        CollectionSensitivity sensitivity,
        ref CollectionChangeModel model,
        ref string? beforeDisplay,
        ref string? afterDisplay)
    {
        var maskBefore = maskEntries && sensitivity.WholeBefore;
        var maskAfter = maskEntries && sensitivity.WholeAfter && model.AfterState != CollectionState.Unknown;
        if (!maskBefore && !maskAfter)
        {
            return;
        }

        beforeDisplay = maskBefore ? SensitiveMask : beforeDisplay;
        afterDisplay = maskAfter ? SensitiveMask : afterDisplay;
        model = new CollectionChangeModel
        {
            BeforeState = maskBefore ? CollectionState.Masked : model.BeforeState,
            AfterState = maskAfter ? CollectionState.Masked : model.AfterState,
            Before = maskBefore ? [] : model.Before,
            After = maskAfter ? [] : model.After,
            IsUnresolved = model.IsUnresolved && !maskAfter
        };
    }

    /// <summary>
    /// Counts the entries of one side of a collection.
    /// </summary>
    private static int CountEntries(JsonElement? collection)
        => collection is { ValueKind: JsonValueKind.Array } array ? array.GetArrayLength() : 0;

    /// <summary>
    /// Reads the entry indices that one side's sensitivity map marks as sensitive beneath a collection path.
    /// </summary>
    /// <param name="path">The structured collection path.</param>
    /// <param name="sensitivity">One side's structured flattened sensitivity map.</param>
    /// <returns>The marked indices, or <c>null</c> when a mark beneath the path is not a plain entry index.</returns>
    private static HashSet<int>? ReadEntryMarks(AttributePath path, Dictionary<AttributePath, string?> sensitivity)
    {
        var marks = new HashSet<int>();
        var childDepth = path.Segments.Length + 1;
        foreach (var entry in sensitivity)
        {
            if (entry.Value != "true"
                || entry.Key.Segments.Length <= path.Segments.Length
                || !entry.Key.StartsWith(path))
            {
                continue;
            }

            if (entry.Key.Segments.Length != childDepth
                || entry.Key.Segments[^1].Kind != AttributePathSegmentKind.Index)
            {
                return null;
            }

            marks.Add(entry.Key.Segments[^1].Index);
        }

        return marks;
    }

    /// <summary>
    /// One collection element ready for diffing. A masked element carries no value and an opaque key.
    /// </summary>
    private readonly record struct PreparedElement(string? Value, CollectionElementKey Key, bool IsMasked);

    /// <summary>
    /// Reads both sides and replaces each masked element by an opaque comparison token. Tokens number the distinct
    /// values of masked elements across both sides, so masked-to-masked equality across sides is value equality,
    /// while a masked element never equals a visible one. The token map lives only in this method.
    /// </summary>
    /// <param name="collection">The detected collection with raw before and after JSON arrays.</param>
    /// <param name="beforeMarks">Indices marked sensitive on the before side.</param>
    /// <param name="afterMarks">Indices marked sensitive on the after side.</param>
    /// <returns>The prepared before and after element lists.</returns>
    private static (List<PreparedElement> Before, List<PreparedElement> After) PrepareElements(
        DetectedCollection collection,
        HashSet<int> beforeMarks,
        HashSet<int> afterMarks)
    {
        var tokens = new Dictionary<CollectionElementKey, string>();
        List<PreparedElement> Prepare(JsonElement? side, HashSet<int> marks)
            => CollectionValues.ReadElements(side).Select((element, index) =>
            {
                if (!marks.Contains(index))
                {
                    return new PreparedElement(element.Value, element.Key, false);
                }

                if (!tokens.TryGetValue(element.Key, out var token))
                {
                    token = "#" + tokens.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    tokens[element.Key] = token;
                }

                return new PreparedElement(null, new CollectionElementKey(JsonValueKind.Undefined, token, Masked: true), true);
            }).ToList();

        var before = Prepare(collection.Before, beforeMarks);
        var after = Prepare(collection.After, afterMarks);
        return (before, after);
    }
}
