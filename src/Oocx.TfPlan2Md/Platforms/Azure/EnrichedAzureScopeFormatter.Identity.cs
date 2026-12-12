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
    /// Gets or sets the run's identity services. While resolution is active, subscription names appear without their ID
    /// and with a legend marker.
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
            return name + identity.NameMarker(subscriptionId, name, IdentitySourceLabels.Mapping("subscriptions"));
        }

        return _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);
    }

    /// <summary>
    /// Returns the subscription label for a role assignment's summary line, which never had an ID next to the name.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The name with a legend marker while resolution is active, the name alone otherwise, or the raw ID.</returns>
    internal string GetSubscriptionSummaryLabel(string subscriptionId, string? resourceAddress = null)
        => Identity is { IsActive: true }
            ? GetSubscriptionTableLabel(subscriptionId, resourceAddress)
            : GetSubscriptionName(subscriptionId, resourceAddress);

    /// <summary>
    /// Returns the management group label for a summary line. While resolution is active, a mapped name carries a legend
    /// marker, and a tenant root group is named without the tenant ID.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The label without an icon.</returns>
    internal string GetManagementGroupSummaryLabel(string managementGroupId, string? resourceAddress = null)
    {
        var marker = GetManagementGroupMarker(managementGroupId);
        return marker is not null && _entityMapper.TryGetTenantName(managementGroupId, out var tenant)
            ? $"{TenantRootPrefix}{tenant}{marker}{TenantRootSuffix}"
            : GetManagementGroupLabel(managementGroupId, resourceAddress) + marker;
    }

    /// <summary>
    /// Returns the legend marker of a mapped management group (or tenant root) while identity resolution is active.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <returns>The marker, or <c>null</c>.</returns>
    internal string? GetManagementGroupMarker(string managementGroupId)
    {
        if (Identity is not { IsActive: true } identity || string.IsNullOrWhiteSpace(managementGroupId))
        {
            return null;
        }

        if (_entityMapper.TryGetTenantName(managementGroupId, out var tenant))
        {
            return identity.NameMarker(managementGroupId, tenant, IdentitySourceLabels.Mapping("tenants"));
        }

        var name = _entityMapper.GetManagementGroupDisplayName(managementGroupId);
        return string.Equals(name, managementGroupId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(name)
            ? null
            : identity.NameMarker(managementGroupId, name, IdentitySourceLabels.Mapping("managementGroups"));
    }

    /// <summary>
    /// Formats a scope label as code. A label with a legend marker holds a resolved name, which is untrusted text.
    /// </summary>
    /// <param name="label">The label, with or without a marker.</param>
    /// <param name="formatCode">The format of a label without a resolved name.</param>
    /// <param name="summary">Whether the text is for a summary line, which is HTML.</param>
    /// <returns>The code-formatted label.</returns>
    private static string FormatCode(string label, Func<string, string> formatCode, bool summary)
    {
        if (!IdentityMarkers.ContainsAny(label))
        {
            return formatCode(label);
        }

        // The summary converter turns markdown code spans into HTML, so the HTML must not contain a backtick.
        return summary
            ? MarkdownHelpers.FormatCodeSummary(label).Replace("`", "&#96;", StringComparison.Ordinal)
            : MarkdownHelpers.FormatNameCodeTable(label);
    }
}
