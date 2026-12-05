using System;
using System.Collections.Generic;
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

            if (attribute.IsLarge || (isTwoSided && !string.Equals(attribute.Before, attribute.After, StringComparison.Ordinal)))
            {
                delegated.Add(attribute.Name);
            }
        }

        return delegated;
    }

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
    {
        var checkTagSkip = singleSidedSkipsTagPrefix
            && change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget
            && !string.IsNullOrWhiteSpace(change.TagsBadges);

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

            return true;
        }

        return false;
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
    internal static void WritePreTableTransition(
        MarkdownWriter writer,
        bool renderedMetadataTable,
        bool renderedTags,
        bool hasTypeHeader,
        bool hasExtraSmallTable)
    {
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
            writer.Heading("Additional Attributes", 4);
            writer.BlankLine();
            return;
        }

        if (hasTypeHeader)
        {
            writer.BlankLine();
        }
    }
}
