using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Compact primitive collection rows for <see cref="ResourceChangeStage"/>.
/// Related feature: docs/features/148-compact-collection-diffs/architecture.md.
/// </summary>
internal sealed partial class ResourceChangeStage
{
    /// <summary>
    /// Builds the single logical row for one primitive collection.
    /// </summary>
    /// <remarks>
    /// Sensitive masking is decided here, once, before any element text or comparison key exists
    /// (docs/features/148-compact-collection-diffs/architecture.md, section 5a). A collection marked sensitive as a
    /// whole is one masked value without elements. Otherwise each entry is masked on each side where that side's
    /// sensitivity map marks it, and a masked entry is compared only with masked entries through opaque tokens.
    /// </remarks>
    /// <param name="change">The Terraform change payload.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="configurationReferences">Configuration references grouped by top-level attribute.</param>
    /// <param name="collection">The detected collection.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <returns>The row, or <c>null</c> when the collection is unchanged and unchanged values are hidden.</returns>
    private AttributeChangeModel? BuildCollectionAttribute(
        Change change,
        string providerName,
        string resourceType,
        IReadOnlyDictionary<string, IReadOnlyList<string>> configurationReferences,
        DetectedCollection collection,
        Dictionary<AttributePath, string?> beforeSensitive,
        Dictionary<AttributePath, string?> afterSensitive)
    {
        var path = collection.Path;
        var afterPath = collection.AfterPath;
        var pathDisplay = path.FormatDisplay();
        var sourcePath = (afterPath ?? collection.BeforePath ?? path).FormatDisplay();
        var sensitivity = ReadSensitivity(collection, beforeSensitive, afterSensitive);
        var wholeSensitive = sensitivity.Whole;
        var isSensitive = sensitivity.Any;
        var wholeMasked = wholeSensitive && !_showSensitive;
        var maskEntries = !wholeSensitive && !_showSensitive;

        var beforeState = CollectionValues.StateOf(collection.Before);
        var afterState = CollectionValues.StateOf(collection.After);
        var (unknownNode, wholeUnknown) = ReadUnknown(change, afterPath, afterState);
        var unknownFlags = wholeUnknown || wholeMasked ? [] : ReadUnknownFlags(unknownNode);
        string? beforeDisplay;
        string? afterDisplay;
        CollectionChangeModel model;
        bool valuesEqual;

        if (wholeMasked)
        {
            beforeDisplay = SensitiveMask;
            afterDisplay = SensitiveMask;
            valuesEqual = string.Equals(RawKey(collection.Before), RawKey(collection.After), StringComparison.Ordinal);
            model = new CollectionChangeModel { BeforeState = CollectionState.Masked, AfterState = CollectionState.Masked };
        }
        else
        {
            var beforeMarks = maskEntries ? sensitivity.BeforeMarks : [];
            var afterMarks = maskEntries ? sensitivity.AfterMarks : [];
            var (before, after) = PrepareElements(collection, beforeMarks, afterMarks);
            model = BuildCollectionModel(
                before,
                after,
                beforeState,
                afterState,
                wholeUnknown,
                unknownFlags,
                ResolveKnownAfterApplyLabel(configurationReferences, path),
                afterMarks);
            (beforeDisplay, afterDisplay) = CanonicalTexts(collection, model, maskEntries && isSensitive, wholeUnknown);
            valuesEqual = !IsCollectionChanged(model);
            MaskWholeSide(maskEntries, sensitivity, ref model, ref beforeDisplay, ref afterDisplay);
        }

        // Only whole-collection sensitivity takes part: with per-entry masking a wholly unknown after side must not
        // turn the visible entries of the before side into one masked value.
        ApplyComputedKnownAfterApplyOverride(change, configurationReferences, path, afterPath, (sensitivity.WholeBefore, sensitivity.WholeAfter), ref beforeDisplay, ref afterDisplay, ref valuesEqual);
        afterDisplay ??= "-";

        if (!_showUnchangedValues && valuesEqual)
        {
            return null;
        }

        var largeness = wholeMasked ? (IsLarge: false, HasCompactDisplay: false) : ClassifyElements(model, providerName, resourceType, sourcePath);
        return new AttributeChangeModel
        {
            Name = pathDisplay,
            Before = beforeDisplay,
            After = afterDisplay,
            IsSensitive = isSensitive,
            IsLarge = largeness.IsLarge,
            HasCompactDisplay = largeness.HasCompactDisplay,
            Collection = model,
            IsUnchanged = valuesEqual
        };
    }

    /// <summary>
    /// Determines whether any known, non-masked element needs the dedicated large-value section, and whether the row
    /// also gets a compact table row (see <see cref="ClassifyLargeness{T}"/>). Masked entries never take part, so a
    /// masked value's length cannot change how the row renders.
    /// </summary>
    private (bool IsLarge, bool HasCompactDisplay) ClassifyElements(CollectionChangeModel model, string providerName, string resourceType, string path)
        => ClassifyLargeness(
            model.Before.Concat(model.After).Where(element => element.Status != CollectionElementStatus.Unknown && !element.IsMasked),
            providerName,
            resourceType,
            static (sourcePath, element) => $"{sourcePath}[{element.Index}]",
            path,
            static element => element.Value);

    /// <summary>
    /// Returns the canonical before and after texts. With masked entries the texts are built from the model, never
    /// from the raw arrays, which still contain the masked values.
    /// </summary>
    private static (string Before, string? After) CanonicalTexts(
        DetectedCollection collection,
        CollectionChangeModel model,
        bool fromModel,
        bool wholeUnknown)
    {
        if (fromModel)
        {
            return (
                CollectionCanonicalText.FromModel(model.BeforeState, model.Before),
                wholeUnknown ? null : CollectionCanonicalText.FromModel(model.AfterState, model.After));
        }

        return (
            CollectionValues.CanonicalText(collection.Before),
            wholeUnknown ? null : CollectionValues.CanonicalText(collection.After));
    }

    /// <summary>
    /// Builds the element lists, statuses and states for a collection that is not masked as a whole.
    /// </summary>
    private static CollectionChangeModel BuildCollectionModel(
        List<PreparedElement> beforeElements,
        List<PreparedElement> afterElements,
        CollectionState beforeState,
        CollectionState afterState,
        bool wholeUnknown,
        List<bool> unknownFlags,
        string unknownLabel,
        HashSet<int> afterMarks)
    {
        var isUnresolved = unknownFlags.Contains(true);

        if (wholeUnknown)
        {
            return new CollectionChangeModel
            {
                BeforeState = beforeState,
                AfterState = CollectionState.Unknown,
                Before = ToModels(beforeElements, Enumerable.Repeat(CollectionElementStatus.Unchanged, beforeElements.Count).ToList())
            };
        }

        if (isUnresolved)
        {
            var count = Math.Max(afterElements.Count, unknownFlags.Count);
            var afterModels = new List<CollectionElementModel>(count);
            for (var index = 0; index < count; index++)
            {
                var unknown = index < unknownFlags.Count && unknownFlags[index];
                if (unknown)
                {
                    // An entry that is both unknown and sensitive uses the combined placeholder of sensitive computed values.
                    var label = afterMarks.Contains(index) ? $"🔒{unknownLabel}" : unknownLabel;
                    afterModels.Add(new CollectionElementModel(index, label, JsonValueKind.Null, CollectionElementStatus.Unknown));
                }
                else if (index >= afterElements.Count)
                {
                    afterModels.Add(new CollectionElementModel(index, null, JsonValueKind.Null, CollectionElementStatus.Unchanged));
                }
                else
                {
                    afterModels.Add(ToModel(afterElements[index], index, CollectionElementStatus.Unchanged));
                }
            }

            return new CollectionChangeModel
            {
                BeforeState = beforeState,
                AfterState = afterModels.Count == 0 ? afterState : CollectionState.Elements,
                Before = ToModels(beforeElements, Enumerable.Repeat(CollectionElementStatus.Unchanged, beforeElements.Count).ToList()),
                After = afterModels,
                IsUnresolved = true
            };
        }

        var diff = CollectionElementDiffer.Diff(beforeElements.ConvertAll(e => e.Key), afterElements.ConvertAll(e => e.Key));
        return new CollectionChangeModel
        {
            BeforeState = beforeState,
            AfterState = afterState,
            Before = ToModels(beforeElements, diff.Before),
            After = ToModels(afterElements, diff.After),
            OrderChanged = diff.OrderChanged
        };
    }


    /// <summary>
    /// Zips prepared elements with their statuses into model records.
    /// </summary>
    private static List<CollectionElementModel> ToModels(
        List<PreparedElement> elements,
        IReadOnlyList<CollectionElementStatus> statuses)
        => elements.Select((element, index) => ToModel(element, index, statuses[index])).ToList();

    /// <summary>
    /// Creates the model record of one element. A masked element keeps only its index and status.
    /// </summary>
    private static CollectionElementModel ToModel(PreparedElement element, int index, CollectionElementStatus status)
        => element.IsMasked
            ? new CollectionElementModel(index, null, JsonValueKind.Undefined, status, IsMasked: true)
            : new CollectionElementModel(index, element.Value, element.Key.Kind, status);

    /// <summary>
    /// Determines whether a collection model describes a visible change.
    /// </summary>
    private static bool IsCollectionChanged(CollectionChangeModel model)
    {
        if (model.IsUnresolved || model.AfterState == CollectionState.Unknown || model.OrderChanged)
        {
            return true;
        }

        if (IsElementless(model.BeforeState) && IsElementless(model.AfterState))
        {
            return false;
        }

        if (model.BeforeState != model.AfterState)
        {
            return true;
        }

        return model.Before.Concat(model.After).Any(element => element.Status != CollectionElementStatus.Unchanged);
    }

    /// <summary>
    /// Determines whether a side holds no elements. Absent, <c>null</c> and <c>[]</c> are equivalent for change
    /// detection, as they were for the previous per-key rows: Terraform writes every unset nested block as <c>[]</c>,
    /// so treating them as different would add an empty row for each unset block on every create and delete.
    /// The states stay distinct in the model and are shown when the other side has elements.
    /// </summary>
    private static bool IsElementless(CollectionState state)
        => state is CollectionState.Absent or CollectionState.Null or CollectionState.Empty;

    /// <summary>
    /// Returns comparable text for a side without exposing it. Absent, <c>null</c> and <c>[]</c> are equivalent, matching
    /// <see cref="IsElementless"/>, so a masked collection follows the same change rule as an unmasked one.
    /// </summary>
    private static string RawKey(JsonElement? side)
        => side switch
        {
            null or { ValueKind: JsonValueKind.Null } => string.Empty,
            { ValueKind: JsonValueKind.Array } array when array.GetArrayLength() == 0 => string.Empty,
            _ => CollectionValues.Compact(side.Value),
        };

    /// <summary>
    /// Reads the <c>after_unknown</c> node of a collection with its after-side indexed path, and whether the collection
    /// is unknown as a whole. A collection that does not exist after (<c>null</c> path) is never unknown.
    /// </summary>
    private static (JsonElement? Node, bool WholeUnknown) ReadUnknown(Change change, AttributePath? afterPath, CollectionState afterState)
    {
        if (afterPath is null)
        {
            return (null, false);
        }

        var wholeUnknown = AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, afterPath)
            && afterState is CollectionState.Absent or CollectionState.Null;
        return (AfterUnknownHelper.TryGetNode(change.AfterUnknown, afterPath), wholeUnknown);
    }

    /// <summary>
    /// Reads per-element unknown flags from an <c>after_unknown</c> node; malformed shapes yield no flags.
    /// </summary>
    private static List<bool> ReadUnknownFlags(JsonElement? node)
        => node is { ValueKind: JsonValueKind.Array } array
            ? array.EnumerateArray().Select(flag => flag.ValueKind == JsonValueKind.True).ToList()
            : [];
}
