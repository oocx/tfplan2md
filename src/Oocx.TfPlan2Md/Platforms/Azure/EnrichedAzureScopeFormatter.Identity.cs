using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Identity resolution of scopes: name-only table labels and legend markers of the mapped subscription, management
/// group or tenant.
/// </summary>
/// <remarks>
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3).
/// </remarks>
internal sealed partial class EnrichedAzureScopeFormatter
{
    /// <summary>
    /// Gets or sets the run's identity services. While resolution is active, table text shows subscription names only
    /// and adds legend markers; summary text keeps its format.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3).
    /// </summary>
    internal IdentityServices? Identity { get; set; }

    /// <summary>
    /// Returns the subscription label for table text: the name with a legend marker while identity resolution is
    /// active, otherwise <c>Name (id)</c> as before.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The label.</returns>
    internal string GetSubscriptionTableLabel(string? subscriptionId, string? resourceAddress = null)
    {
        if (Identity is { IsActive: true } identity
            && !string.IsNullOrWhiteSpace(subscriptionId)
            && _entityMapper.TryGetSubscriptionName(subscriptionId, out var name))
        {
            return name + identity.TableMarker(subscriptionId, name, IdentitySourceLabels.Mapping("subscriptions"));
        }

        return _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);
    }

    /// <summary>
    /// Returns the legend marker of a mapped management group (or tenant root) while identity resolution is active.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <param name="summary">Whether the marker is for a summary line, which never shows an ID suffix.</param>
    /// <returns>The marker, or <c>null</c>.</returns>
    internal string? GetManagementGroupMarker(string managementGroupId, bool summary = false)
    {
        if (Identity is not { IsActive: true } identity || string.IsNullOrWhiteSpace(managementGroupId))
        {
            return null;
        }

        if (_entityMapper.TryGetTenantName(managementGroupId, out var tenant))
        {
            return CreateMarker(identity, managementGroupId, tenant, "tenants", summary);
        }

        var name = _entityMapper.GetManagementGroupDisplayName(managementGroupId);
        return string.Equals(name, managementGroupId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(name)
            ? null
            : CreateMarker(identity, managementGroupId, name, "managementGroups", summary);
    }

    /// <summary>
    /// Returns the legend marker of the subscription or management group whose name a summary line shows for a scope
    /// (see <see cref="FormatScope"/>). The summary text itself keeps its format (feature 147).
    /// </summary>
    /// <param name="scopeInfo">The parsed scope.</param>
    /// <returns>The marker, or <c>null</c> when nothing in the scope is mapped or resolution is off.</returns>
    internal string? GetSummaryMarker(ScopeInfo scopeInfo)
    {
        if (scopeInfo.Level == ScopeLevel.ManagementGroup)
        {
            return GetManagementGroupMarker(scopeInfo.Name, summary: true);
        }

        return Identity is { IsActive: true } identity
            && scopeInfo.Level != ScopeLevel.Unknown
            && !string.IsNullOrWhiteSpace(scopeInfo.SubscriptionId)
            && _entityMapper.TryGetSubscriptionName(scopeInfo.SubscriptionId, out var name)
                ? CreateMarker(identity, scopeInfo.SubscriptionId, name, "subscriptions", summary: true)
                : null;
    }

    /// <inheritdoc cref="GetSummaryMarker(ScopeInfo)"/>
    /// <param name="scope">The scope string.</param>
    internal string? GetSummaryMarker(string? scope) => GetSummaryMarker(AzureScopeParser.Parse(scope));

    /// <summary>
    /// Creates a marker for a mapped entity.
    /// </summary>
    /// <param name="identity">The identity services.</param>
    /// <param name="id">The identifier.</param>
    /// <param name="name">The mapped name.</param>
    /// <param name="section">The mapping section.</param>
    /// <param name="summary">Whether the marker is for a summary line.</param>
    /// <returns>The marker.</returns>
    private static string? CreateMarker(IdentityServices identity, string id, string name, string section, bool summary)
    {
        var source = IdentitySourceLabels.Mapping(section);
        return summary ? identity.SummaryMarker(id, name, source) : identity.TableMarker(id, name, source);
    }

    /// <summary>
    /// Formats a scope label as code. A label with a legend marker holds a resolved name, which is untrusted text.
    /// </summary>
    /// <param name="label">The label, with or without a marker.</param>
    /// <param name="formatCode">The format of a label without a resolved name.</param>
    /// <returns>The code-formatted label.</returns>
    private static string FormatCode(string label, Func<string, string> formatCode)
        => IdentityMarkers.ContainsAny(label) ? MarkdownHelpers.FormatNameCodeTable(label) : formatCode(label);
}
