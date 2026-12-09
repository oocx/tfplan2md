using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

namespace Oocx.TfPlan2Md.Providers.AzApi.Renderers;

/// <summary>
/// Shared composition helpers for <see cref="AzApiResourceRenderer"/> and <see cref="AzApiUpdateResourceRenderer"/>
/// when delegating changed metadata, unconsumed top-level attributes, and large attributes to
/// <see cref="DefaultResourceRenderer"/>.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal static class AzApiCompositionSupport
{
    /// <summary>
    /// Identifies top-level attributes in <paramref name="managedAttributes"/> that changed on two-sided actions
    /// or are large, so they flow to <see cref="DefaultResourceRenderer"/> instead of single-sided metadata tables.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="managedAttributes">Attribute names rendered by custom header/metadata sections.</param>
    /// <returns>Set of attribute names delegated to default attribute/large-value rendering.</returns>
    internal static HashSet<string> GetDelegatedTopLevelAttributes(
        ResourceChangeModel change,
        IReadOnlySet<string> managedAttributes)
    {
        var delegated = new HashSet<string>(StringComparer.Ordinal);
        var isTwoSided = IsTwoSidedAction(change.Action);

        foreach (var attribute in change.AttributeChanges)
        {
            if (!managedAttributes.Contains(attribute.Name))
            {
                continue;
            }

            if (attribute.IsLarge || (isTwoSided && IsChanged(change, attribute)))
            {
                delegated.Add(attribute.Name);
            }
        }

        return delegated;
    }

    /// <summary>
    /// Checks whether a top-level attribute changed. A masked attribute shows <c>(sensitive)</c> on both sides, so its raw
    /// values decide, and a changed sensitive attribute still moves to the attribute table as a masked change row
    /// (docs/issues/167-rendering-fixes/analysis.md, scope D).
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="attribute">The top-level attribute change.</param>
    /// <returns><c>true</c> when the attribute differs between the before and after state.</returns>
    private static bool IsChanged(ResourceChangeModel change, AttributeChangeModel attribute)
    {
        if (!attribute.IsSensitive)
        {
            return !string.Equals(attribute.Before, attribute.After, StringComparison.Ordinal);
        }

        return !string.Equals(RawText(change.BeforeJson, attribute.Name), RawText(change.AfterJson, attribute.Name), StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns the raw JSON text of a top-level attribute, for comparison only.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <param name="name">The top-level attribute name.</param>
    /// <returns>The raw text, or <c>null</c> when absent.</returns>
    private static string? RawText(object? state, string name)
        => state is JsonElement { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(name, out var value)
            ? value.GetRawText()
            : null;

    /// <summary>
    /// Determines whether an attribute path equals <paramref name="root"/> or descends from it.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="root">The root attribute name.</param>
    /// <returns><c>true</c> if matched; otherwise <c>false</c>.</returns>
    internal static bool MatchesPathPrefix(string path, string root)
        => string.Equals(path, root, StringComparison.Ordinal)
           || path.StartsWith(root + ".", StringComparison.Ordinal)
           || path.StartsWith(root + "[", StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a resource action renders two-sided Before/After columns.
    /// </summary>
    /// <param name="action">Normalized Terraform action name.</param>
    /// <returns><c>true</c> for update or replace actions; otherwise <c>false</c>.</returns>
    internal static bool IsTwoSidedAction(string action)
        => action is TerraformActions.Update or TerraformActions.Replace;

    /// <summary>
    /// Checks whether any flattened attribute under <paramref name="prefix"/> has changes or is large.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="prefix">Top-level prefix such as <c>tags</c>.</param>
    /// <param name="requireDiffForSmall">When <c>true</c>, unchanged small descendants do not trigger delegation.</param>
    /// <returns><c>true</c> if any matching attribute changed or is large; otherwise <c>false</c>.</returns>
    internal static bool HasChangedOrLargeUnderPrefix(ResourceChangeModel change, string prefix, bool requireDiffForSmall)
    {
        foreach (var attribute in change.AttributeChanges)
        {
            if (!MatchesPathPrefix(attribute.Name, prefix))
            {
                continue;
            }

            if (attribute.IsLarge || (requireDiffForSmall && !string.Equals(attribute.Before, attribute.After, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether a specific flattened attribute path was classified as large.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="path">Exact attribute path to check.</param>
    /// <returns><c>true</c> if the path corresponds to a large attribute; otherwise <c>false</c>.</returns>
    internal static bool IsLargeAttributePath(ResourceChangeModel change, string path)
    {
        foreach (var attribute in change.AttributeChanges)
        {
            if (attribute.IsLarge && string.Equals(attribute.Name, path, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Evaluates whether an attribute path on <c>azapi_resource</c> is already rendered by custom AzApi sections.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="path">Flattened attribute path.</param>
    /// <param name="metadataAttributes">Top-level metadata keys managed by custom tables.</param>
    /// <param name="delegatedMetadata">Metadata keys delegated to the fallback attribute table.</param>
    /// <param name="renderCustomTags">Whether small tags render in the custom pre-table block.</param>
    /// <returns><c>true</c> if the path is excluded from default rendering; otherwise <c>false</c>.</returns>
    internal static bool ShouldExcludeResourcePath(
        ResourceChangeModel change,
        string path,
        IReadOnlySet<string> metadataAttributes,
        IReadOnlySet<string> delegatedMetadata,
        bool renderCustomTags)
    {
        if (MatchesPathPrefix(path, "body") || MatchesPathPrefix(path, "output"))
        {
            return true;
        }

        if (metadataAttributes.Contains(path) && !delegatedMetadata.Contains(path))
        {
            return true;
        }

        return renderCustomTags
            && MatchesPathPrefix(path, "tags")
            && !IsLargeAttributePath(change, path);
    }

    /// <summary>
    /// Collects unexcluded small attributes that <see cref="DefaultResourceRenderer"/> would emit in an attribute table.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="excludePath">Path exclusion predicate.</param>
    /// <param name="singleSidedSkipsTagPrefix">When <c>true</c>, accounts for <c>ShouldSkipTagAttribute</c> filtering.</param>
    /// <returns>Unexcluded small attribute change models in display order.</returns>
    internal static IReadOnlyList<AttributeChangeModel> GetUnexcludedSmallAttributes(
        ResourceChangeModel change,
        Func<string, bool> excludePath,
        bool singleSidedSkipsTagPrefix)
    {
        var checkTagSkip = singleSidedSkipsTagPrefix
            && change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget
            && !string.IsNullOrWhiteSpace(change.TagsBadges);

        var result = new List<AttributeChangeModel>();
        foreach (var attribute in change.AttributeChanges)
        {
            if (attribute.IsLarge || excludePath(attribute.Name))
            {
                continue;
            }

            if (checkTagSkip && attribute.Name.StartsWith("tags.", StringComparison.Ordinal))
            {
                continue;
            }

            result.Add(attribute);
        }

        return result;
    }

    /// <summary>
    /// Determines whether <see cref="DefaultResourceRenderer"/> will emit an attribute table for unexcluded small attributes.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="excludePath">Path exclusion predicate.</param>
    /// <param name="singleSidedSkipsTagPrefix">When <c>true</c>, accounts for <c>ShouldSkipTagAttribute</c> filtering.</param>
    /// <returns><c>true</c> when an attribute table will follow <c>RenderPreTableSection</c>; otherwise <c>false</c>.</returns>
    internal static bool WillRenderAttributeTable(
        ResourceChangeModel change,
        Func<string, bool> excludePath,
        bool singleSidedSkipsTagPrefix)
        => GetUnexcludedSmallAttributes(change, excludePath, singleSidedSkipsTagPrefix).Count > 0;

    /// <summary>
    /// Captures the planned attribute-table merging state for single-sided or two-sided AzApi resource rendering.
    /// </summary>
    /// <param name="ExtraSmallAttributes">Extra small attributes merged into the single-sided metadata table.</param>
    /// <param name="MergedPaths">Attribute path set excluded from <see cref="DefaultResourceRenderer"/> after merging.</param>
    /// <param name="HasTwoSidedExtraSmallTable">Whether a two-sided action still emits a fallback attribute table.</param>
    internal sealed record AzApiTableMergePlan(
        IReadOnlyList<AttributeChangeModel> ExtraSmallAttributes,
        IReadOnlySet<string>? MergedPaths,
        bool HasTwoSidedExtraSmallTable);

    /// <summary>
    /// Plans single-sided metadata + small-attribute table merging or two-sided fallback detection.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="baseExcludePath">Base path exclusion predicate before single-sided merging.</param>
    /// <returns>The <see cref="AzApiTableMergePlan"/> for rendering.</returns>
    internal static AzApiTableMergePlan PlanAttributeTableMerge(
        ResourceChangeModel change,
        Func<string, bool> baseExcludePath)
    {
        var isSingleSided = !IsTwoSidedAction(change.Action);
        var extraSmall = isSingleSided
            ? GetUnexcludedSmallAttributes(change, baseExcludePath, singleSidedSkipsTagPrefix: true)
            : [];
        var mergedPaths = extraSmall.Count > 0
            ? extraSmall.Select(attribute => attribute.Name).ToHashSet(StringComparer.Ordinal)
            : null;
        var hasTwoSidedTable = !isSingleSided
            && WillRenderAttributeTable(change, baseExcludePath, singleSidedSkipsTagPrefix: true);
        return new AzApiTableMergePlan(extraSmall, mergedPaths, hasTwoSidedTable);
    }

    /// <summary>
    /// Appends single-sided extra small attributes into an already open AzApi <c>Attribute | Value</c> table.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="mergePlan">Merge plan providing extra small attributes.</param>
    /// <param name="context">Render context.</param>
    internal static void WriteExtraSingleSidedRows(
        MarkdownWriter writer,
        ResourceChangeModel change,
        AzApiTableMergePlan mergePlan,
        IRenderContext context)
    {
        DefaultResourceRenderer.AppendSingleValueRows(writer, change, mergePlan.ExtraSmallAttributes, context);
    }

    /// <summary>
    /// Writes spacing or a section heading separating a preceding metadata section from the fallback attribute table
    /// so markdown table row normalization never merges consecutive tables.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="renderedMetadataTable">Whether a preceding metadata table was rendered.</param>
    /// <param name="renderedTags">Whether the tags list was rendered after the metadata table.</param>
    /// <param name="hasTypeHeader">Whether a <c>**Type:**</c> line was rendered.</param>
    /// <param name="hasExtraSmallTable">Whether <see cref="DefaultResourceRenderer"/> will emit a small attribute table next.</param>
    /// <param name="mergedSingleSided">Whether single-sided extra attributes were already merged into the metadata table.</param>
    internal static void WritePreTableTransition(
        MarkdownWriter writer,
        bool renderedMetadataTable,
        bool renderedTags,
        bool hasTypeHeader,
        bool hasExtraSmallTable,
        bool mergedSingleSided = false)
    {
        if (mergedSingleSided)
        {
            if (!renderedTags && renderedMetadataTable)
            {
                writer.BlankLine();
            }

            return;
        }

        if (!hasExtraSmallTable)
        {
            return;
        }

        if (renderedTags)
        {
            writer.BlankLine();
            return;
        }

        if (renderedMetadataTable)
        {
            writer.BlankLine();
            writer.ResourceHeading("Additional Attributes", 4);
            writer.BlankLine();
            return;
        }

        if (hasTypeHeader)
        {
            writer.BlankLine();
        }
    }
}
