using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Payloads;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzApi.Models;

/// <summary>
/// The facts that identify an AzAPI resource and do not change in the plan: type, name, parent, location and tags.
/// </summary>
/// <remarks>
/// Format-neutral. A fact that changes, or is large, is not one: it stays in the attribute table with both values
/// (<see cref="AzApiAttributeOwnership"/>, the rule of the markdown metadata table).
/// Related feature: docs/features/028-azapi-resource-template, docs/features/163-complete-attribute-rendering.
/// </remarks>
/// <param name="Fields">The facts, in display order.</param>
/// <param name="Tags">The unchanged tags of an updated or replaced resource, from the masked state; the attribute view shows the other ones.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads the facts from the rows and the masked state (docs/features/171-html-output/).")]
internal sealed record AzApiFacts(IReadOnlyList<AzApiFact> Fields, IReadOnlyList<KeyValuePair<string, string>> Tags)
{
    /// <summary>
    /// Reads the facts of a resource.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attributes">The attributes with their labels.</param>
    /// <returns>The facts.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads the facts from the rows and the masked state (docs/features/171-html-output/).")]
    internal static AzApiFacts Create(ResourceChangeModel change, IReadOnlyList<(string Attribute, string Label)> attributes)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(attributes);
        var before = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var oneSided = before || change.Action == TerraformActions.Create;
        var state = before ? change.MaskedBeforeJson : change.MaskedAfterJson ?? change.MaskedBeforeJson;
        var changed = AzApiAttributeOwnership.GetDelegatedTopLevelAttributes(change, attributes.Select(attribute => attribute.Attribute).ToHashSet(StringComparer.Ordinal));
        var fields = new List<AzApiFact>();
        foreach (var (attribute, label) in attributes)
        {
            var row = change.AttributeChanges.FirstOrDefault(candidate => string.Equals(candidate.Name, attribute, StringComparison.Ordinal));
            if (changed.Contains(attribute) || (!oneSided && row is { IsUnchanged: false }))
            {
                continue;
            }

            var value = Value(state, attribute, before ? row?.Before : row?.After);
            if (!string.IsNullOrEmpty(value))
            {
                fields.Add(new AzApiFact(attribute, label, value, row));
            }
        }

        return new AzApiFacts(fields, oneSided || attributes.Count == 0 ? [] : UnchangedTags(change));
    }

    /// <summary>
    /// Returns the tags of a resource whose tags have no attribute rows.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The tags.</returns>
    private static List<KeyValuePair<string, string>> UnchangedTags(ResourceChangeModel change)
        => change.AttributeChanges.Any(row => PayloadPaths.MatchesPathPrefix(row.Name, "tags"))
            ? []
            : AzApiMetadataExtractor.Extract(change).Tags?.ToList() ?? [];

    /// <summary>
    /// Returns the value of an attribute from the masked state. A value known only after apply is only in its row.
    /// </summary>
    /// <param name="state">The masked state.</param>
    /// <param name="attribute">The attribute.</param>
    /// <param name="rowValue">The value in the attribute's row, or <c>null</c>.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static string? Value(object? state, string attribute, string? rowValue)
    {
        var value = ElementTableBuilder.Navigate(state, attribute) is { } node ? ElementTableBuilder.Scalar(node) : null;
        return string.IsNullOrEmpty(value) ? rowValue : value;
    }
}

/// <summary>
/// One fact.
/// </summary>
/// <param name="Attribute">The attribute.</param>
/// <param name="Label">The label.</param>
/// <param name="Value">The value from the masked state, or the text of a value known only after apply.</param>
/// <param name="Row">The attribute row the fact shows, or <c>null</c> when the resource has none because nothing changed.</param>
internal sealed record AzApiFact(string Attribute, string Label, string Value, AttributeChangeModel? Row);
