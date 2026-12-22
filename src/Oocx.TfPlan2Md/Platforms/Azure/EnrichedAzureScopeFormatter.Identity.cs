using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;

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
        => SubscriptionName(subscriptionId) is { } reference
            ? reference.Name + Identity!.Markers.Intern(reference)
            : _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);

    /// <summary>
    /// Returns the subscription for a role assignment's summary line, which never had an ID next to the name.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The icon and the name, with its identity while resolution is active, or the raw ID.</returns>
    internal DisplayValue SubscriptionSummary(string subscriptionId, string? resourceAddress = null)
    {
        var reference = SubscriptionName(subscriptionId);
        return MarkdownHelpers.SummaryDisplay("subscription_id", reference?.Name ?? GetSubscriptionName(subscriptionId, resourceAddress)).WithIdentity(reference);
    }

    /// <summary>
    /// Returns the management group label of a scope for table text. While resolution is active, a mapped name carries
    /// a legend marker, and a tenant root group is named without the tenant ID.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The label without an icon.</returns>
    internal string GetManagementGroupScopeLabel(string managementGroupId, string? resourceAddress = null)
    {
        var (label, reference, afterName) = ManagementGroupName(managementGroupId, resourceAddress);
        return reference is null ? label : label.Insert(label.Length - afterName, Identity!.Markers.Intern(reference));
    }

    /// <summary>
    /// Returns the part that shows a management group.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The part.</returns>
    internal DisplayPart ManagementGroupPart(string managementGroupId, string? resourceAddress = null)
    {
        var (label, reference, afterName) = ManagementGroupName(managementGroupId, resourceAddress);
        var text = AzureLabelFormatter.FormatManagementGroupLabel(label);
        return reference is null
            ? DisplayPart.Code(text)
            : DisplayPart.ForName(text, reference) with { AfterName = afterName, IsVerbatimInMarkdown = true };
    }

    /// <summary>
    /// Returns the part that shows the subscription of a scope: the name while resolution is active, otherwise
    /// <c>Name (id)</c>.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The part.</returns>
    private DisplayPart SubscriptionPart(string? subscriptionId, string? resourceAddress)
    {
        if (SubscriptionName(subscriptionId) is { } reference)
        {
            return DisplayPart.ForName(IdentityServices.Label(IdentityIcons.Subscription, reference.Name!), reference) with { IsVerbatimInMarkdown = true };
        }

        var mapped = _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);
        var label = string.IsNullOrWhiteSpace(mapped) ? subscriptionId : mapped;
        return DisplayPart.Code(string.IsNullOrWhiteSpace(label) ? string.Empty : IdentityServices.Label(IdentityIcons.Subscription, label)) with { IsVerbatimInMarkdown = true };
    }

    /// <summary>
    /// Returns the reference behind a mapped subscription name while identity resolution is active.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID.</param>
    /// <returns>The reference, or <c>null</c>.</returns>
    private DisplayIdentityReference? SubscriptionName(string? subscriptionId)
        => Identity is { IsActive: true } identity
            && !string.IsNullOrWhiteSpace(subscriptionId)
            && _entityMapper.TryGetSubscriptionName(subscriptionId, out var name)
            ? identity.NameReference(subscriptionId, name, IdentitySourceLabels.Mapping("subscriptions"))
            : null;

    /// <summary>
    /// Returns the label of a management group and the reference behind a mapped name while identity resolution is active.
    /// </summary>
    /// <param name="managementGroupId">The management group ID.</param>
    /// <param name="resourceAddress">The referencing resource address, for diagnostics.</param>
    /// <returns>The label without an icon, the reference, and the number of characters after the name.</returns>
    private (string Label, DisplayIdentityReference? Reference, int AfterName) ManagementGroupName(string managementGroupId, string? resourceAddress)
    {
        if (Identity is { IsActive: true } identity && !string.IsNullOrWhiteSpace(managementGroupId))
        {
            if (_entityMapper.TryGetTenantName(managementGroupId, out var tenant))
            {
                return ($"{TenantRootPrefix}{tenant}{TenantRootSuffix}", identity.NameReference(managementGroupId, tenant, IdentitySourceLabels.Mapping("tenants")), TenantRootSuffix.Length);
            }

            var name = _entityMapper.GetManagementGroupDisplayName(managementGroupId);
            if (!string.IsNullOrWhiteSpace(name) && !string.Equals(name, managementGroupId, StringComparison.OrdinalIgnoreCase))
            {
                return (GetManagementGroupLabel(managementGroupId, resourceAddress), identity.NameReference(managementGroupId, name, IdentitySourceLabels.Mapping("managementGroups")), 0);
            }
        }

        return (GetManagementGroupLabel(managementGroupId, resourceAddress), null, 0);
    }
}
