using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Builds a ReportModel from a TerraformPlan.
/// </summary>
internal partial class ReportModelBuilder
{
    /// <summary>
    /// Merges parent-child relationships by moving child rows into parent models.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    /// <param name="allChanges">The full list of resource change models to update.</param>
    private void MergeParentChildRelationships(List<ResourceChangeModel> allChanges)
    {
        if (_parentChildRelationshipRegistry.GetAllChildResourceTypes().Count == 0)
        {
            // Even without parent-child relationships, invoke callbacks for extensibility
            InvokePostMergeCallbacks(allChanges);
            return;
        }

        var changesByType = allChanges
            .GroupBy(change => change.Type, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        var removedChildren = new HashSet<ResourceChangeModel>();

        foreach (var parent in allChanges)
        {
            var relationships = _parentChildRelationshipRegistry.GetRelationshipsForParent(parent.Type);
            if (relationships.Count == 0)
            {
                continue;
            }

            var groups = new List<ChildResourceGroup>();
            var inlineAttributeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var removedBefore = removedChildren.ToHashSet();

            foreach (var relationship in relationships)
            {
                var allInlineRows = BuildInlineRows(parent, relationship);
                var allSeparateRows = BuildSeparateRows(parent, relationship, changesByType, removedChildren);
                var inlineRows = HideUnchangedRows(parent, allInlineRows);
                var separateRows = HideUnchangedRows(parent, allSeparateRows);

                // Inline children are rendered by the child table even when all of them are hidden as unchanged, so
                // their attribute rows never fall back to the generic table (docs/features/158-name-matched-object-lists).
                if (allInlineRows.Count > 0 && !string.IsNullOrWhiteSpace(relationship.InlineAttributeName))
                {
                    inlineAttributeNames.Add(relationship.InlineAttributeName!);
                }

                // Keep parent-child groups whose children are all hidden as unchanged so renderers can emit the
                // heading and one-line unchanged count note (#679). Empty inline arrays without children still skip.
                if (allInlineRows.Count == 0 && allSeparateRows.Count == 0)
                {
                    continue;
                }

                groups.Add(CreateChildResourceGroup(relationship, allInlineRows, inlineRows, allSeparateRows, separateRows));
            }

            // The HTML report renders merged children as nested resources (171 architecture §3.4).
            parent.MergedChildResources = allChanges.Where(child => removedChildren.Contains(child) && !removedBefore.Contains(child)).ToList();

            if (groups.Count == 0)
            {
                continue;
            }

            // Merge groups with duplicate labels (e.g., DNS Records from multiple record types)
            // into a single group to ensure ONE table per label
            var mergedGroups = MergeGroupsByLabel(groups);

            var usesDefaultSummaryHtml = string.Equals(parent.SummaryHtml, BuildSummaryHtml(parent), StringComparison.Ordinal);
            if (RemoveInlineAttributeChanges(parent, inlineAttributeNames))
            {
                parent.ChangedAttributesSummary = BuildChangedAttributesSummary(parent);
                if (usesDefaultSummaryHtml)
                {
                    ResourceSummaryHtmlBuilder.ApplyDefault(parent);
                }
            }

            parent.ChildResourceGroups = mergedGroups;
            UpdateParentSummaryWithChildCounts(parent);
        }

        allChanges.RemoveAll(removedChildren.Contains);

        // Invoke provider-specific post-merge callbacks
        InvokePostMergeCallbacks(allChanges);
    }

    /// <summary>
    /// Merges child resource groups with duplicate labels into single groups.
    /// </summary>
    /// <param name="groups">The child resource groups to merge.</param>
    /// <returns>The merged list with one group per unique label.</returns>
    /// <remarks>
    /// Related issue: docs/issues/072-dns-nsg-table-duplication/analysis.md.
    /// Addresses issue where DNS records of different types (A, CNAME, MX, TXT) create separate tables
    /// instead of one merged "DNS Records" table with a Type column.
    /// </remarks>
    private static List<ChildResourceGroup> MergeGroupsByLabel(List<ChildResourceGroup> groups)
    {
        if (groups.Count <= 1)
        {
            return groups;
        }

        var groupsByLabel = groups
            .GroupBy(g => g.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var mergedGroups = new List<ChildResourceGroup>();
        foreach (var labelGroup in groupsByLabel)
        {
            if (!labelGroup.Skip(1).Any())
            {
                mergedGroups.Add(labelGroup.First());
                continue;
            }

            // Merge multiple groups with same label into one
            var firstGroup = labelGroup.First();
            var allRows = labelGroup.SelectMany(g => g.Rows).ToList();
            var hasAnyMixedSources = labelGroup.Any(g => g.HasMixedSources);
            var hasAnyExternalResources = labelGroup.Any(g => g.HasExternalResources);

            var mergedGroup = new ChildResourceGroup
            {
                Label = firstGroup.Label,
                SingularItemLabel = firstGroup.SingularItemLabel,
                PluralItemLabel = firstGroup.PluralItemLabel,
                Columns = firstGroup.Columns, // Use first group's columns (should be same for same label)
                Rows = allRows,
                HiddenUnchangedRows = labelGroup.SelectMany(g => g.HiddenUnchangedRows).ToList(),
                HasMixedSources = hasAnyMixedSources,
                HasExternalResources = hasAnyExternalResources
            };

            mergedGroups.Add(mergedGroup);
        }

        return mergedGroups;
    }

    /// <summary>
    /// Invokes all registered post-merge callbacks after parent-child merging completes.
    /// </summary>
    /// <param name="allChanges">All resource changes after merging.</param>
    /// <remarks>
    /// Callbacks are invoked with error handling to prevent one provider from breaking others.
    /// Related issue: docs/issues/059-parent-child-summary-member-counts/analysis.md.
    /// </remarks>
    private void InvokePostMergeCallbacks(List<ResourceChangeModel> allChanges)
    {
        EnsurePostMergeCallbacksInitialized();

        foreach (var callback in _postMergeCallbacks!)
        {
            try
            {
                callback(allChanges, _principalMapper);
            }
            catch (Exception)
            {
                // Suppress callback errors to prevent one provider from breaking others
                // In production scenarios, this would be logged
            }
        }
    }

    /// <summary>
    /// Removes inline child attributes from the parent attribute change list when those children are rendered in tables.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    /// <param name="parent">The parent resource change model to update.</param>
    /// <param name="inlineAttributeNames">Inline attribute names to exclude from the attribute table.</param>
    /// <returns>True when attribute changes were removed; otherwise, false.</returns>
    private static bool RemoveInlineAttributeChanges(ResourceChangeModel parent, HashSet<string> inlineAttributeNames)
    {
        // Named elements of inline lists are pruned with their rows, so no orphan group header remains.
        // Related feature: docs/features/158-name-matched-object-lists/design.md (section 10).
        if (inlineAttributeNames.Count > 0 && parent.NamedElements.Count > 0)
        {
            parent.NamedElements = parent.NamedElements
                .Where(element => !IsInlineAttributeName(element.Path, inlineAttributeNames))
                .ToList();
        }

        if (inlineAttributeNames.Count == 0 || parent.AttributeChanges.Count == 0)
        {
            return false;
        }

        if (parent.AttributeChanges is not List<AttributeChangeModel> changes)
        {
            return false;
        }

        var originalCount = changes.Count;

        // The HTML report renders these rows itself instead of the pre-formatted child table (171 architecture §3.4).
        parent.MergedInlineAttributeChanges = changes.Where(attr => IsInlineAttributeName(attr.Name, inlineAttributeNames)).ToList();
        changes.RemoveAll(attr => IsInlineAttributeName(attr.Name, inlineAttributeNames));

        return changes.Count != originalCount;
    }

    /// <summary>
    /// Creates a merged <see cref="ChildResourceGroup"/> retaining both visible and hidden unchanged rows.
    /// </summary>
    /// <param name="relationship">Parent-child relationship definition.</param>
    /// <param name="allInlineRows">All extracted inline child rows.</param>
    /// <param name="inlineRows">Visible inline child rows after filtering unchanged items.</param>
    /// <param name="allSeparateRows">All extracted separate child rows.</param>
    /// <param name="separateRows">Visible separate child rows after filtering unchanged items.</param>
    /// <returns>The constructed child resource group.</returns>
    private static ChildResourceGroup CreateChildResourceGroup(
        ParentChildRelationship relationship,
        List<ChildResourceRow> allInlineRows,
        List<ChildResourceRow> inlineRows,
        List<ChildResourceRow> allSeparateRows,
        List<ChildResourceRow> separateRows)
    {
        var rows = inlineRows.Concat(separateRows).ToList();
        var hiddenRows = new List<ChildResourceRow>();
        AppendHiddenRows(allInlineRows, inlineRows, hiddenRows);
        AppendHiddenRows(allSeparateRows, separateRows, hiddenRows);

        return new ChildResourceGroup
        {
            Label = relationship.ChildGroupLabel,
            SingularItemLabel = relationship.SingularItemLabel,
            PluralItemLabel = relationship.PluralItemLabel,
            Columns = relationship.TableColumns,
            Rows = rows,
            HasMixedSources = allInlineRows.Count > 0 && allSeparateRows.Count > 0,
            HiddenUnchangedRows = hiddenRows,
            HasExternalResources = allSeparateRows.Count > 0 || rows.Exists(r =>
                !string.IsNullOrEmpty(r.TerraformResource) && !r.TerraformResource.Contains("attribute"))
        };
    }

    /// <summary>
    /// Collects child rows hidden from display into <paramref name="destination"/>.
    /// </summary>
    /// <param name="allRows">Complete row list before hiding unchanged items.</param>
    /// <param name="visibleRows">Visible row list after filtering.</param>
    /// <param name="destination">Accumulator list receiving hidden rows.</param>
    private static void AppendHiddenRows(
        List<ChildResourceRow> allRows,
        List<ChildResourceRow> visibleRows,
        List<ChildResourceRow> destination)
    {
        foreach (var row in allRows)
        {
            if (!visibleRows.Exists(shown => ReferenceEquals(shown, row)))
            {
                destination.Add(row);
            }
        }
    }

    /// <summary>
    /// Hides unchanged child rows on parent update and replace unless unchanged values are shown (U1, #679).
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="rows">All child rows of one relationship source.</param>
    /// <returns>The rows to show.</returns>
    private List<ChildResourceRow> HideUnchangedRows(ResourceChangeModel parent, List<ChildResourceRow> rows)
    {
        if (_showUnchangedValues || parent.Action is not (UpdateAction or ReplaceAction or TerraformActions.ReplaceKeep))
        {
            return rows;
        }

        return rows.FindAll(row => !string.Equals(row.ChangeIndicator, ActionIcons.Unchanged, StringComparison.Ordinal));
    }

    /// <summary>
    /// Determines whether an attribute name belongs to an inline child attribute.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    /// <param name="attributeName">The flattened attribute name from the plan.</param>
    /// <param name="inlineAttributeNames">Inline attribute names to match against.</param>
    /// <returns>True when the attribute name should be excluded.</returns>
    private static bool IsInlineAttributeName(string attributeName, HashSet<string> inlineAttributeNames)
    {
        foreach (var inlineName in inlineAttributeNames)
        {
            if (attributeName.Equals(inlineName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (attributeName.StartsWith(inlineName + "[", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (attributeName.StartsWith(inlineName + ".", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Builds inline child rows from parent state attributes.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition to apply.</param>
    /// <returns>The inline child rows extracted from the parent state.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1502:Avoid excessive complexity", Justification = "Complexity arises from handling multiple action types (create/update/delete) with different merge strategies. Breaking into smaller methods would reduce readability.")]
    private List<ChildResourceRow> BuildInlineRows(ResourceChangeModel parent, ParentChildRelationship relationship)
    {
        if (string.IsNullOrWhiteSpace(relationship.InlineAttributeName))
        {
            return [];
        }

        var attributeName = relationship.InlineAttributeName!;
        var rows = new List<ChildResourceRow>();

        // Row extractors read the masked states, so sensitive values show as (sensitive) in the child rows; tokens keep
        // matching and change detection intact (docs/issues/167-rendering-fixes/analysis.md, scope D).
        var afterEntries = ExtractInlineEntries(parent.MaskedAfterJson, attributeName);
        var beforeEntries = ExtractInlineEntries(parent.MaskedBeforeJson, attributeName);

        if (parent.Action == CreateAction)
        {
            foreach (var entry in afterEntries)
            {
                if (TryBuildInlineRow(parent, relationship, entry.Element, ActionIcons.Add, attributeName, out var row))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }

        if (parent.Action is DeleteAction or ForgetAction)
        {
            var indicator = parent.Action == ForgetAction ? ActionIcons.Forget : ActionIcons.Delete;
            foreach (var entry in beforeEntries)
            {
                if (TryBuildInlineRow(parent, relationship, entry.Element, indicator, attributeName, out var row))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }

        var beforeLookup = BuildInlineEntryLookup(beforeEntries);
        foreach (var entry in afterEntries)
        {
            if (beforeLookup.TryGetValue(entry.Key, out var beforeQueue) && beforeQueue.Count > 0)
            {
                var beforeEntry = beforeQueue.Dequeue();

                // Check if the inline child actually changed by comparing JSON content
                if (JsonElementsEqual(beforeEntry.Element, entry.Element))
                {
                    // Unchanged: values are identical
                    if (TryBuildInlineRow(parent, relationship, entry.Element, ActionIcons.Unchanged, attributeName, out var row))
                    {
                        rows.Add(row);
                    }
                }
                else
                {
                    // Modified: values differ, build diff row
                    if (TryBuildInlineDiffRow(parent, relationship, beforeEntry.Element, entry.Element, attributeName, out var diffRow))
                    {
                        rows.Add(diffRow);
                    }
                }
                continue;
            }

            if (TryBuildInlineRow(parent, relationship, entry.Element, ActionIcons.Add, attributeName, out var addedRow))
            {
                rows.Add(addedRow);
            }
        }

        foreach (var remaining in FlattenInlineEntries(beforeLookup))
        {
            if (TryBuildInlineRow(parent, relationship, remaining.Element, ActionIcons.Delete, attributeName, out var row))
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    /// <summary>
    /// Builds separate child rows by matching child resources to the parent.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition to apply.</param>
    /// <param name="changesByType">Lookup of changes by resource type.</param>
    /// <param name="removedChildren">Set of child resources already marked for removal.</param>
    /// <returns>The list of matched child rows.</returns>
    private List<ChildResourceRow> BuildSeparateRows(
        ResourceChangeModel parent,
        ParentChildRelationship relationship,
        Dictionary<string, List<ResourceChangeModel>> changesByType,
        HashSet<ResourceChangeModel> removedChildren)
    {
        if (string.IsNullOrWhiteSpace(relationship.ChildReferenceAttribute))
        {
            return [];
        }

        if (!changesByType.TryGetValue(relationship.ChildResourceType, out var candidates))
        {
            return [];
        }

        var parentState = ResolveStateForAction(parent);
        var parentId = GetFlatValue(parentState, relationship.ParentIdAttribute);
        if (string.IsNullOrWhiteSpace(parentId))
        {
            return BuildSeparateRowsByReference(parent, relationship, candidates, removedChildren);
        }

        var rows = new List<ChildResourceRow>();
        foreach (var child in candidates)
        {
            if (ReferenceEquals(child, parent))
            {
                continue;
            }

            if (removedChildren.Contains(child))
            {
                continue;
            }

            var childState = ResolveStateForAction(child);
            var childReference = GetFlatValue(childState, relationship.ChildReferenceAttribute!);
            if (!(string.Equals(childReference, parentId, StringComparison.OrdinalIgnoreCase) || IsNameHidden(parent, child, relationship))
                || !IsParentOf(parent, child, relationship, changesByType[parent.Type]))
            {
                continue;
            }

            if (!TryBuildSeparateRow(child, relationship, out var row))
            {
                continue;
            }

            rows.Add(row);
            removedChildren.Add(child);
            MoveFindingsToParent(parent, child);
        }

        return rows;
    }

    /// <summary>
    /// Builds separate child rows by matching configuration references when parent IDs are unknown.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition to apply.</param>
    /// <param name="candidates">The candidate child resources to inspect.</param>
    /// <param name="removedChildren">Set of child resources already marked for removal.</param>
    /// <returns>The list of matched child rows.</returns>
    private List<ChildResourceRow> BuildSeparateRowsByReference(
        ResourceChangeModel parent,
        ParentChildRelationship relationship,
        List<ResourceChangeModel> candidates,
        HashSet<ResourceChangeModel> removedChildren)
    {
        if (_configurationReferenceIndex.Count == 0)
        {
            return [];
        }

        var rows = new List<ChildResourceRow>();
        var parentAddress = parent.Address;
        var parentIdReference = string.Concat(parentAddress, ".", relationship.ParentIdAttribute);

        foreach (var child in candidates)
        {
            if (ReferenceEquals(child, parent))
            {
                continue;
            }

            if (removedChildren.Contains(child))
            {
                continue;
            }

            var normalizedAddress = NormalizeResourceAddressForConfigurationLookup(child.Address);
            if (!_configurationReferenceIndex.TryGetValue((normalizedAddress, relationship.ChildReferenceAttribute!), out var references))
            {
                continue;
            }

            if (!ReferencesParent(references, parentAddress, parentIdReference))
            {
                continue;
            }

            if (!TryBuildSeparateRow(child, relationship, out var row))
            {
                continue;
            }

            rows.Add(row);
            removedChildren.Add(child);
            MoveFindingsToParent(parent, child);
        }

        return rows;
    }

    /// <summary>
    /// Normalizes resource addresses for configuration lookups by removing instance keys.
    /// </summary>
    /// <param name="address">The resource address to normalize.</param>
    /// <returns>The normalized address without instance keys.</returns>
    private static string NormalizeResourceAddressForConfigurationLookup(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return string.Empty;
        }

        if (!address.EndsWith(']'))
        {
            return address;
        }

        var bracketIndex = address.LastIndexOf('[', StringComparison.Ordinal);
        return bracketIndex < 0 ? address : address[..bracketIndex];
    }

    /// <summary>
    /// Determines whether reference values point to the expected parent resource.
    /// </summary>
    /// <param name="references">The reference values extracted from configuration.</param>
    /// <param name="parentAddress">The parent resource address.</param>
    /// <param name="parentIdReference">The parent address plus ID attribute.</param>
    /// <returns><c>true</c> when a reference matches the parent.</returns>
    private static bool ReferencesParent(
        IReadOnlyList<string> references,
        string parentAddress,
        string parentIdReference)
    {
        return references.Any(reference =>
            string.Equals(reference, parentAddress, StringComparison.OrdinalIgnoreCase)
            || string.Equals(reference, parentIdReference, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Updates the parent summary HTML with aggregated child change counts.
    /// </summary>
    /// <param name="parent">The parent resource change model to update.</param>
    private static void UpdateParentSummaryWithChildCounts(ResourceChangeModel parent)
    {
        if (parent.ChildResourceGroups.Count == 0)
        {
            return;
        }

        var childCounts = BuildChildCounts(parent.ChildResourceGroups);
        if (childCounts.Count == 0)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(parent.SummaryHtml))
        {
            ResourceSummaryHtmlBuilder.ApplyDefault(parent);
        }

        var childSummary = string.Join(DisplayPart.SeparatorText, childCounts);
        parent.SummaryHtml = parent.SummaryHtml!.Contains(" — ", StringComparison.Ordinal)
            ? $"{parent.SummaryHtml} | {childSummary}"
            : $"{parent.SummaryHtml} — {childSummary}";
        parent.SummaryDetails = new DisplayValue(
            [.. parent.SummaryDetails?.Parts ?? [], .. childCounts.SelectMany(count => new[] { DisplayPart.Separator, DisplayPart.Plain(count) })]);
    }

    /// <summary>
    /// Builds the child resource counts for the summary line.
    /// </summary>
    /// <param name="groups">The child groups to summarize.</param>
    /// <returns>One text per label and change; empty when no rows exist.</returns>
    private static List<string> BuildChildCounts(IReadOnlyList<ChildResourceGroup> groups)
    {
        var segments = new List<string>();

        foreach (var group in groups)
        {
            if (group.Rows.Count == 0)
            {
                continue;
            }

            var label = group.Label.ToLowerInvariant();
            var counts = group.Rows
                .GroupBy(row => row.ChangeIndicator)
                .ToDictionary(grouping => grouping.Key, grouping => grouping.Count(), StringComparer.Ordinal);

            foreach (var indicator in GetSummaryIndicatorOrder())
            {
                if (!counts.TryGetValue(indicator, out var count))
                {
                    continue;
                }

                segments.Add($"{indicator}{NonBreakingSpace}{count} {label}");
            }
        }

        return segments;
    }

    /// <summary>
    /// Defines the priority order for child summary indicators.
    /// </summary>
    /// <returns>Ordered list of change indicators.</returns>
    private static IReadOnlyList<string> GetSummaryIndicatorOrder()
    {
        return
        [
            ActionIcons.Add,
            ActionIcons.Update,
            ActionIcons.Replace,
            ActionIcons.ReplaceKeepRow,
            ActionIcons.Delete,
            ActionIcons.Forget
        ];
    }

    /// <summary>
    /// Resolves the state object to use based on the resource action.
    /// </summary>
    /// <param name="change">The resource change model to evaluate.</param>
    /// <returns>The most relevant JSON state for the change action.</returns>
    private static object? ResolveStateForAction(ResourceChangeModel change)
    {
        return change.Action is DeleteAction or ForgetAction ? change.BeforeJson : change.AfterJson ?? change.BeforeJson;
    }

    /// <summary>
    /// Builds a row for an inline child entry.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition.</param>
    /// <param name="childState">The inline child JSON state.</param>
    /// <param name="changeIndicator">The change indicator to use.</param>
    /// <param name="attributeName">The inline attribute name.</param>
    /// <returns>The constructed child row.</returns>
    private ChildResourceRow BuildInlineRow(
        ResourceChangeModel parent,
        ParentChildRelationship relationship,
        JsonElement childState,
        string changeIndicator,
        string attributeName)
    {
        var values = relationship.RowExtractor.ExtractRow(childState, parent.ProviderName, _valueFormatterRegistry, _iconProviderRegistry);

        return new ChildResourceRow
        {
            ChangeIndicator = changeIndicator,
            Values = values,
            TerraformResource = FormatInlineResourceLabel(attributeName)
        };
    }

    /// <summary>
    /// Attempts to build an inline child row while guarding against extractor failures.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition.</param>
    /// <param name="childState">The inline child JSON state.</param>
    /// <param name="changeIndicator">The change indicator to use.</param>
    /// <param name="attributeName">The inline attribute name.</param>
    /// <param name="row">The constructed row when successful.</param>
    /// <returns><c>true</c> when the row was created; otherwise <c>false</c>.</returns>
    private bool TryBuildInlineRow(
        ResourceChangeModel parent,
        ParentChildRelationship relationship,
        JsonElement childState,
        string changeIndicator,
        string attributeName,
        out ChildResourceRow row)
    {
        try
        {
            row = BuildInlineRow(parent, relationship, childState, changeIndicator, attributeName);
            return true;
        }
        catch (Exception)
        {
            row = null!;
            return false;
        }
    }

    /// <summary>
    /// Attempts to build an inline child diff row while guarding against extractor failures.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="relationship">The relationship definition.</param>
    /// <param name="beforeState">The inline child JSON state before the change.</param>
    /// <param name="afterState">The inline child JSON state after the change.</param>
    /// <param name="attributeName">The inline attribute name.</param>
    /// <param name="row">The constructed row when successful.</param>
    /// <returns><c>true</c> when the row was created; otherwise <c>false</c>.</returns>
    private bool TryBuildInlineDiffRow(
        ResourceChangeModel parent,
        ParentChildRelationship relationship,
        JsonElement beforeState,
        JsonElement afterState,
        string attributeName,
        out ChildResourceRow row)
    {
        try
        {
            var values = relationship.RowExtractor.ExtractDiffRow(
                beforeState,
                afterState,
                parent.ProviderName,
                _valueFormatterRegistry,
                _iconProviderRegistry,
                _largeValueFormat);

            row = new ChildResourceRow
            {
                ChangeIndicator = ActionIcons.Update,
                Values = values,
                TerraformResource = FormatInlineResourceLabel(attributeName)
            };
            return true;
        }
        catch (Exception)
        {
            row = null!;
            return false;
        }
    }

    /// <summary>
    /// Compares two JSON elements for deep equality.
    /// </summary>
    /// <param name="a">The first JSON element.</param>
    /// <param name="b">The second JSON element.</param>
    /// <returns><c>true</c> when the elements are structurally and value-wise equal; otherwise <c>false</c>.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1502:Avoid excessive complexity", Justification = "Complexity is inherent to deep JSON comparison requiring type-specific equality checks for all JSON value kinds. Simpler alternatives would sacrifice correctness.")]
    private static bool JsonElementsEqual(JsonElement a, JsonElement b)
    {
        if (a.ValueKind != b.ValueKind)
        {
            return false;
        }

        switch (a.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.True:
            case JsonValueKind.False:
                return true;

            case JsonValueKind.Number:
                return a.GetRawText() == b.GetRawText();

            case JsonValueKind.String:
                return a.GetString() == b.GetString();

            case JsonValueKind.Array:
                if (a.GetArrayLength() != b.GetArrayLength())
                {
                    return false;
                }

                var aArray = a.EnumerateArray().ToList();
                var bArray = b.EnumerateArray().ToList();
                for (var i = 0; i < aArray.Count; i++)
                {
                    if (!JsonElementsEqual(aArray[i], bArray[i]))
                    {
                        return false;
                    }
                }
                return true;

            case JsonValueKind.Object:
                var aProps = a.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                var bProps = b.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

                if (aProps.Count != bProps.Count)
                {
                    return false;
                }

                foreach (var prop in aProps)
                {
                    if (!bProps.TryGetValue(prop.Key, out var bValue))
                    {
                        return false;
                    }

                    if (!JsonElementsEqual(prop.Value, bValue))
                    {
                        return false;
                    }
                }
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Builds a row for a separate child resource.
    /// </summary>
    /// <param name="child">The child resource change model.</param>
    /// <param name="relationship">The relationship definition.</param>
    /// <returns>The constructed child row.</returns>
    /// <remarks>
    /// Row extractors read the child's masked states, so sensitive values show as (sensitive) in the parent's child table
    /// (docs/issues/167-rendering-fixes/analysis.md, scope D).
    /// </remarks>
    private ChildResourceRow BuildSeparateRow(
        ResourceChangeModel child,
        ParentChildRelationship relationship)
    {
        // For UPDATE actions, use diff extractor with both before and after states
        if (child.Action == UpdateAction)
        {
            // Inject metadata for both states
            var enrichedBefore = InjectResourceTypeMetadata(child.MaskedBeforeJson, child.Type);
            var enrichedAfter = InjectResourceTypeMetadata(child.MaskedAfterJson, child.Type);

            var values = relationship.RowExtractor.ExtractDiffRow(
                enrichedBefore,
                enrichedAfter,
                child.ProviderName,
                _valueFormatterRegistry,
                _iconProviderRegistry,
                _largeValueFormat);

            return new ChildResourceRow
            {
                ChangeIndicator = ActionIcons.Update,
                Values = values,
                TerraformResource = child.Address,
                OriginalResourceAddress = child.Address
            };
        }

        // For CREATE/DELETE actions, use single state extractor
        // Inject resource type metadata for row extractors that need it (e.g., DNS)
        var maskedState = child.Action is DeleteAction or ForgetAction ? child.MaskedBeforeJson : child.MaskedAfterJson ?? child.MaskedBeforeJson;
        var enrichedState = InjectResourceTypeMetadata(maskedState, child.Type);
        var singleStateValues = relationship.RowExtractor.ExtractRow(enrichedState, child.ProviderName, _valueFormatterRegistry, _iconProviderRegistry);

        return new ChildResourceRow
        {
            ChangeIndicator = GetChildActionIndicator(child.Action),
            Values = singleStateValues,
            TerraformResource = child.Address,
            OriginalResourceAddress = child.Address
        };
    }

    /// <summary>
    /// Attempts to build a separate child row while guarding against extractor failures.
    /// </summary>
    /// <param name="child">The child resource change model.</param>
    /// <param name="relationship">The relationship definition.</param>
    /// <param name="row">The constructed row when successful.</param>
    /// <returns><c>true</c> when the row was created; otherwise <c>false</c>.</returns>
    private bool TryBuildSeparateRow(
        ResourceChangeModel child,
        ParentChildRelationship relationship,
        out ChildResourceRow row)
    {
        try
        {
            row = BuildSeparateRow(child, relationship);
            return true;
        }
        catch (Exception)
        {
            row = null!;
            return false;
        }
    }

    /// <summary>
    /// Moves child findings to the parent resource while preserving the original address.
    /// </summary>
    /// <param name="parent">The parent resource change model.</param>
    /// <param name="child">The child resource change model.</param>
    private static void MoveFindingsToParent(ResourceChangeModel parent, ResourceChangeModel child)
    {
        if (child.CodeAnalysisFindings.Count == 0)
        {
            return;
        }

        var updated = parent.CodeAnalysisFindings.ToList();
        updated.AddRange(child.CodeAnalysisFindings);
        parent.CodeAnalysisFindings = updated;
    }

    /// <summary>
    /// Formats the inline attribute label for display in the Terraform Resource column.
    /// </summary>
    /// <param name="attributeName">The inline attribute name.</param>
    /// <returns>The formatted inline resource label.</returns>
    private static string FormatInlineResourceLabel(string attributeName)
    {
        return string.IsNullOrWhiteSpace(attributeName) ? string.Empty : $"{attributeName} attribute";
    }

    /// <summary>
    /// Injects resource type metadata into child state for row extractors that need it.
    /// </summary>
    /// <param name="childState">The original child state.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <returns>The enriched state with metadata, or original if not JsonElement.</returns>
    private static object? InjectResourceTypeMetadata(object? childState, string resourceType)
    {
        if (childState is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return childState;
        }

        // Create a new JSON object with metadata injected
        using var stream = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();

            // Copy all existing properties
            foreach (var property in element.EnumerateObject())
            {
                property.WriteTo(writer);
            }

            // Add metadata
            writer.WriteStartObject("_tfplan2md_metadata");
            writer.WriteString("resource_type", resourceType);
            writer.WriteEndObject();

            writer.WriteEndObject();
        }

        stream.Position = 0;
        return JsonDocument.Parse(stream).RootElement.Clone();
    }

    /// <summary>
    /// Extracts a flat attribute value from the JSON state.
    /// </summary>
    /// <param name="state">The JSON state to inspect.</param>
    /// <param name="attributeName">The attribute name to resolve.</param>
    /// <returns>The attribute value, or null when missing.</returns>
    private static string? GetFlatValue(object? state, string attributeName)
    {
        if (string.IsNullOrWhiteSpace(attributeName))
        {
            return null;
        }

        var flatState = JsonFlattener.ConvertToFlatDictionary(state);
        return flatState.TryGetValue(attributeName, out var value) ? value : null;
    }

    /// <summary>
    /// Extracts inline child entries from a parent JSON state.
    /// </summary>
    /// <param name="state">The parent JSON state to inspect.</param>
    /// <param name="attributeName">The inline attribute name.</param>
    /// <returns>The list of inline child entries.</returns>
    private static List<InlineChildEntry> ExtractInlineEntries(object? state, string attributeName)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        if (!element.TryGetProperty(attributeName, out var property))
        {
            return [];
        }

        // Explicitly check and return empty if not an Array to prevent JsonElementHasWrongType exception
        // Related issue: 071-json-parsing-error-azurerm-resources
        if (property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var results = new List<InlineChildEntry>();
        foreach (var item in property.EnumerateArray())
        {
            var key = item.ValueKind == JsonValueKind.String
                ? item.GetString() ?? string.Empty
                : item.GetRawText();

            results.Add(new InlineChildEntry(key, item));
        }

        return results;
    }

    /// <summary>
    /// Builds a lookup for inline child entries to support set-based comparison.
    /// </summary>
    /// <param name="entries">The inline entries to index.</param>
    /// <returns>A lookup keyed by the entry signature.</returns>
    private static Dictionary<string, Queue<InlineChildEntry>> BuildInlineEntryLookup(
        IEnumerable<InlineChildEntry> entries)
    {
        var lookup = new Dictionary<string, Queue<InlineChildEntry>>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (!lookup.TryGetValue(entry.Key, out var queue))
            {
                queue = new Queue<InlineChildEntry>();
                lookup[entry.Key] = queue;
            }

            queue.Enqueue(entry);
        }

        return lookup;
    }

    /// <summary>
    /// Flattens remaining inline entries in a lookup to a list.
    /// </summary>
    /// <param name="lookup">The inline entry lookup.</param>
    /// <returns>The remaining entries.</returns>
    private static IEnumerable<InlineChildEntry> FlattenInlineEntries(
        Dictionary<string, Queue<InlineChildEntry>> lookup)
    {
        foreach (var queue in lookup.Values)
        {
            while (queue.Count > 0)
            {
                yield return queue.Dequeue();
            }
        }
    }

    /// <summary>
    /// Maps a resource action to a child change indicator.
    /// </summary>
    /// <param name="action">The resource action string.</param>
    /// <returns>The change indicator icon.</returns>
    private static string GetChildActionIndicator(string action)
    {
        return action switch
        {
            CreateAction or DeleteAction or ForgetAction or UpdateAction or ReplaceAction => TerraformActions.GetSymbol(action),
            TerraformActions.ReplaceKeep => ActionIcons.ReplaceKeepRow,
            _ => ActionIcons.Unchanged
        };
    }

    /// <summary>
    /// Represents a single inline child entry used for diffing.
    /// </summary>
    /// <param name="Key">The comparison key for the entry.</param>
    /// <param name="Element">The underlying JSON element.</param>
    private sealed record InlineChildEntry(string Key, JsonElement Element);
}
