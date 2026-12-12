using System;
using Oocx.TfPlan2Md.MarkdownGeneration;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Formats Azure scope details with subscription and management group display names.
/// </summary>
/// <remarks>
/// This formatter composes <see cref="AzureScopeParser"/> output with mapped display names
/// for subscriptions, management groups, and tenants.
/// Related feature: docs/features/065-tenant-display-mapping/specification.md.
/// </remarks>
internal sealed class EnrichedAzureScopeFormatter
{
    /// <summary>
    /// Icon for subscription identifiers.
    /// </summary>
    private const string SubscriptionIcon = "🔑";

    /// <summary>
    /// Icon for resource group identifiers.
    /// </summary>
    private const string ResourceGroupIcon = "📁";

    /// <summary>
    /// Icon for resource name identifiers.
    /// </summary>
    private const string ResourceNameIcon = "🆔";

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
    /// <param name="summary">Whether the text is for a summary line, which keeps its format (feature 147).</param>
    /// <returns>The formatted scope description.</returns>
    internal string FormatScope(string? scope, string? resourceAddress = null, bool summary = false)
    {
        var parsed = AzureScopeParser.Parse(scope);
        return Format(parsed, resourceAddress, summary);
    }

    /// <summary>
    /// Gets or sets the run's identity services. While resolution is active, table text shows subscription names only
    /// and adds legend markers; summary text keeps its format.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3).
    /// </summary>
    internal MarkdownGeneration.Identity.IdentityServices? Identity { get; set; }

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
            return name + identity.TableMarker(subscriptionId, name, MarkdownGeneration.Identity.IdentitySourceLabels.Mapping("subscriptions"));
        }

        return _entityMapper.GetSubscriptionDisplayName(subscriptionId, resourceAddress);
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
    /// <param name="summary">Whether the text is for a summary line, which keeps its format (feature 147).</param>
    /// <returns>The formatted scope description.</returns>
    internal string Format(ScopeInfo scopeInfo, string? resourceAddress = null, bool summary = false)
    {
        if (scopeInfo.Level == ScopeLevel.Unknown)
        {
            return scopeInfo.Details;
        }

        var subscriptionDisplay = summary
            ? _entityMapper.GetSubscriptionDisplayName(scopeInfo.SubscriptionId, resourceAddress)
            : GetSubscriptionTableLabel(scopeInfo.SubscriptionId, resourceAddress);
        var subscriptionLabel = string.IsNullOrWhiteSpace(subscriptionDisplay)
            ? scopeInfo.SubscriptionId ?? string.Empty
            : subscriptionDisplay;
        var subscriptionValue = FormatSubscriptionLabel(subscriptionLabel);
        var resourceGroupValue = FormatResourceGroupLabel(scopeInfo.ResourceGroup);
        var resourceNameValue = FormatResourceNameLabel(scopeInfo.Name);

        return scopeInfo.Level switch
        {
            ScopeLevel.ManagementGroup => FormatManagementGroup(scopeInfo.Name, resourceAddress, summary),
            ScopeLevel.Subscription => $"subscription `{subscriptionValue}`",
            ScopeLevel.ResourceGroup => $"`{resourceGroupValue}` in subscription `{subscriptionValue}`",
            ScopeLevel.Resource when !string.IsNullOrWhiteSpace(scopeInfo.ResourceGroup) =>
                $"{scopeInfo.Type} `{resourceNameValue}` in resource group `{resourceGroupValue}` of subscription `{subscriptionValue}`",
            ScopeLevel.Resource => $"{scopeInfo.Type} `{resourceNameValue}` in subscription `{subscriptionValue}`",
            _ => scopeInfo.Details
        };
    }

    /// <summary>
    /// Formats management group scopes with tenant-root detection.
    /// </summary>
    /// <param name="managementGroupId">The management group identifier.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the management group.</param>
    /// <param name="summary">Whether the text is for a summary line (no legend marker).</param>
    /// <returns>The formatted management group scope description.</returns>
    private string FormatManagementGroup(string managementGroupId, string? resourceAddress, bool summary)
    {
        var label = GetManagementGroupLabel(managementGroupId, resourceAddress);
        var formatted = FormatManagementGroupScopeLabel(label);
        var marker = summary ? null : GetManagementGroupMarker(managementGroupId);
        return marker is null || !formatted.EndsWith('`') ? formatted : formatted[..^1] + marker + "`";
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
    private static string? CreateMarker(MarkdownGeneration.Identity.IdentityServices identity, string id, string name, string section, bool summary)
    {
        var source = MarkdownGeneration.Identity.IdentitySourceLabels.Mapping(section);
        return summary ? identity.SummaryMarker(id, name, source) : identity.TableMarker(id, name, source);
    }

    /// <summary>
    /// Formats management group labels for scope text with inline code around display names.
    /// </summary>
    /// <param name="label">The resolved management group label.</param>
    /// <returns>Formatted scope label with icon and inline code where appropriate.</returns>
    private static string FormatManagementGroupScopeLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return string.Empty;
        }

        if (TryParseTenantRootLabel(label, out var tenantName))
        {
            var tenantLabel = $"{AzureLabelFormatter.ManagementGroupIcon}{AzureLabelFormatter.NonBreakingSpace}" +
                $"{TenantRootPrefix}{tenantName}{TenantRootSuffix}";
            return MarkdownHelpers.FormatCodeTable(tenantLabel);
        }

        var managementGroupLabel = $"{AzureLabelFormatter.ManagementGroupIcon}{AzureLabelFormatter.NonBreakingSpace}{label}";
        return MarkdownHelpers.FormatCodeTable(managementGroupLabel);
    }

    /// <summary>
    /// Attempts to parse the tenant display name from a tenant root management group label.
    /// </summary>
    /// <param name="label">The label to parse.</param>
    /// <param name="tenantName">The extracted tenant display name when present.</param>
    /// <returns>True when the label matches the tenant root pattern; otherwise false.</returns>
    private static bool TryParseTenantRootLabel(string label, out string tenantName)
    {
        if (!label.StartsWith(TenantRootPrefix, StringComparison.Ordinal)
            || !label.EndsWith(TenantRootSuffix, StringComparison.Ordinal)
            || label.Length <= TenantRootPrefix.Length + TenantRootSuffix.Length)
        {
            tenantName = string.Empty;
            return false;
        }

        tenantName = label.Substring(
            TenantRootPrefix.Length,
            label.Length - TenantRootPrefix.Length - TenantRootSuffix.Length);
        return !string.IsNullOrWhiteSpace(tenantName);
    }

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
            return $"Tenant {tenantName} root";
        }

        var managementGroupName = _entityMapper.GetManagementGroupDisplayName(managementGroupId, resourceAddress);
        return string.IsNullOrWhiteSpace(managementGroupName) ? managementGroupId : managementGroupName;
    }

    /// <summary>
    /// Formats a subscription label with the subscription icon when available.
    /// </summary>
    /// <param name="subscriptionLabel">The subscription label to format.</param>
    /// <returns>Subscription label with icon prefix.</returns>
    private static string FormatSubscriptionLabel(string subscriptionLabel)
    {
        if (string.IsNullOrWhiteSpace(subscriptionLabel))
        {
            return string.Empty;
        }

        return $"{SubscriptionIcon}{AzureLabelFormatter.NonBreakingSpace}{subscriptionLabel}";
    }

    /// <summary>
    /// Formats a resource group label with the resource group icon when available.
    /// </summary>
    /// <param name="resourceGroup">The resource group label to format.</param>
    /// <returns>Resource group label with icon prefix.</returns>
    private static string FormatResourceGroupLabel(string? resourceGroup)
    {
        if (string.IsNullOrWhiteSpace(resourceGroup))
        {
            return string.Empty;
        }

        return $"{ResourceGroupIcon}{AzureLabelFormatter.NonBreakingSpace}{resourceGroup}";
    }

    /// <summary>
    /// Formats a resource name label with the ID icon when available.
    /// </summary>
    /// <param name="resourceName">The resource name to format.</param>
    /// <returns>Resource name with icon prefix.</returns>
    private static string FormatResourceNameLabel(string? resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            return string.Empty;
        }

        return $"{ResourceNameIcon}{AzureLabelFormatter.NonBreakingSpace}{resourceName}";
    }
}
