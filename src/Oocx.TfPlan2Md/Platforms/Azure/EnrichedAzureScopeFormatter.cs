using System;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Formats Azure scope details with subscription and management group display names.
/// </summary>
/// <remarks>
/// This formatter composes <see cref="AzureScopeParser"/> output with mapped display names
/// for subscriptions, management groups, and tenants.
/// Related feature: docs/features/065-tenant-display-mapping/specification.md.
/// </remarks>
internal sealed partial class EnrichedAzureScopeFormatter
{
    /// <summary>
    /// Prefix used to identify tenant root management group labels.
    /// </summary>
    private const string TenantRootPrefix = "Tenant ";

    /// <summary>
    /// Suffix used to identify tenant root management group labels.
    /// </summary>
    private const string TenantRootSuffix = " root";

    /// <summary>
    /// The entity mapper used to resolve display names.
    /// </summary>
    private readonly AzureEntityMapper _entityMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="EnrichedAzureScopeFormatter"/> class.
    /// </summary>
    /// <param name="entityMapper">Mapper used to resolve entity display names.</param>
    internal EnrichedAzureScopeFormatter(AzureEntityMapper entityMapper)
    {
        ArgumentNullException.ThrowIfNull(entityMapper);
        _entityMapper = entityMapper;
    }

    /// <summary>
    /// Formats an Azure resource scope string with display name enrichment.
    /// </summary>
    /// <param name="scope">The Azure scope string to format.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <returns>The formatted scope description.</returns>
    internal DisplayValue FormatScope(string? scope, string? resourceAddress = null)
    {
        var parsed = AzureScopeParser.Parse(scope);
        return Format(parsed, resourceAddress);
    }

    /// <summary>
    /// Resolves a subscription display label using the configured mappings.
    /// </summary>
    /// <param name="subscriptionId">The subscription identifier.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the subscription.</param>
    /// <returns>The subscription label with display name enrichment when available.</returns>
    /// <remarks>
    /// Related feature: docs/features/063-azure-display-enhancements/specification.md.
    /// </remarks>
    internal string GetSubscriptionDisplayName(string? subscriptionId, string? resourceAddress = null)
    {
        return _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);
    }

    /// <summary>
    /// Resolves the subscription name without ID suffix for summary contexts.
    /// </summary>
    /// <param name="subscriptionId">The subscription identifier.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the subscription.</param>
    /// <returns>
    /// The display name when a mapping exists, or the raw subscription ID as a fallback.
    /// Unlike <see cref="GetSubscriptionDisplayName"/>, no "(id)" suffix is appended.
    /// </returns>
    /// <remarks>
    /// Related issue: docs/issues/574-subscription-name-in-role-assignment-summary/analysis.md.
    /// </remarks>
    internal string GetSubscriptionName(string? subscriptionId, string? resourceAddress = null)
    {
        return _entityMapper.GetSubscriptionName(subscriptionId, resourceAddress);
    }

    /// <summary>
    /// Formats an already-parsed scope with display name enrichment.
    /// </summary>
    /// <param name="scopeInfo">The parsed scope information.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <returns>The formatted scope description.</returns>
    internal DisplayValue Format(ScopeInfo scopeInfo, string? resourceAddress = null)
        => scopeInfo.Level == ScopeLevel.ManagementGroup
            ? new([ManagementGroupPart(scopeInfo.Name, resourceAddress)])
            : AzureScopeParser.Describe(scopeInfo, SubscriptionPart(scopeInfo.SubscriptionId, resourceAddress));

    /// <summary>
    /// Resolves the display label for a management group, including tenant-root naming when applicable.
    /// </summary>
    /// <param name="managementGroupId">The management group identifier.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the management group.</param>
    /// <returns>The management group display label without icon formatting.</returns>
    /// <remarks>
    /// Related feature: docs/features/065-tenant-display-mapping/specification.md.
    /// </remarks>
    internal string GetManagementGroupLabel(string managementGroupId, string? resourceAddress = null)
    {
        var tenantName = _entityMapper.GetTenantDisplayName(managementGroupId, resourceAddress);
        if (!string.IsNullOrWhiteSpace(tenantName) && !tenantName.Equals(managementGroupId, StringComparison.OrdinalIgnoreCase))
        {
            return $"{TenantRootPrefix}{tenantName}{TenantRootSuffix}";
        }

        var managementGroupName = _entityMapper.GetManagementGroupDisplayName(managementGroupId, resourceAddress);
        return string.IsNullOrWhiteSpace(managementGroupName) ? managementGroupId : managementGroupName;
    }
}
