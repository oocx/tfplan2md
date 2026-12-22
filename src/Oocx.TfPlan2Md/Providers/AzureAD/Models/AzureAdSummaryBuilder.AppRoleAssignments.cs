using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Models;

/// <summary>
/// App role assignment summary builder for Azure AD resources.
/// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
/// </summary>
internal static partial class AzureAdSummaryBuilder
{
    /// <summary>
    /// Resource type for Azure AD app role assignments.
    /// </summary>
    private const string AppRoleAssignmentResourceType = "azuread_app_role_assignment";

    /// <summary>
    /// Resource type for Azure AD directory role assignments.
    /// </summary>
    private const string DirectoryRoleAssignmentResourceType = "azuread_directory_role_assignment";

    /// <summary>
    /// Resource type for Azure AD delegated permission grants.
    /// </summary>
    private const string DelegatedPermissionGrantResourceType = "azuread_service_principal_delegated_permission_grant";

    /// <summary>
    /// Attribute that names the target of an assignment or grant. Its icon marks that role, not the target's kind.
    /// </summary>
    private const string ResourceObjectIdAttribute = "resource_object_id";

    /// <summary>
    /// Builds the summary details for Azure AD app role assignment resources.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="appRoleResolver">Resolver for app role GUIDs.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildAppRoleAssignmentSummary(
        ResourceChangeModel model,
        object? state,
        IPrincipalMapper principalMapper,
        IAppRoleResolver? appRoleResolver,
        IconProviderRegistry? iconProviderRegistry)
    {
        var appRoleId = JsonStateReader.GetStringProperty(state, "app_role_id");
        var principalObjectId = JsonStateReader.GetStringProperty(state, "principal_object_id");
        var resourceObjectId = JsonStateReader.GetStringProperty(state, ResourceObjectIdAttribute);
        var principalDisplayName = JsonStateReader.GetStringProperty(state, "principal_display_name");
        var resourceDisplayName = JsonStateReader.GetStringProperty(state, "resource_display_name");

        // Resolve app role name
        var roleName = ResolveAppRoleName(appRoleId, appRoleResolver);

        // Resolve principal name: 1. IPrincipalMapper → 2. computed principal_display_name → 3. raw GUID
        var principalName = ResolvePrincipalName(principalObjectId, principalMapper, principalDisplayName);

        // Resolve resource name: 1. IPrincipalMapper → 2. computed resource_display_name → 3. raw GUID
        var resourceName = ResolvePrincipalName(resourceObjectId, principalMapper, resourceDisplayName);

        // Build summary text: {principal} → {role} → {resource}
        var principalSummary = BuildResolvedPrincipalSummary(
            model, "principal_object_id", principalObjectId ?? string.Empty, principalName, iconProviderRegistry, principalMapper);
        var roleSummary = FormatSummaryId(model, "app_role_id", appRoleId, roleName, iconProviderRegistry);
        var resourceSummary = BuildResolvedPrincipalSummary(
            model, ResourceObjectIdAttribute, resourceObjectId ?? string.Empty, resourceName, iconProviderRegistry, principalMapper);

        return JoinWithArrows(principalSummary, roleSummary, resourceSummary);
    }

    /// <summary>
    /// Builds the summary details for Azure AD directory role assignment resources.
    /// Shows the principal and the directory role.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildDirectoryRoleAssignmentSummary(
        ResourceChangeModel model,
        object? state,
        IPrincipalMapper principalMapper,
        IconProviderRegistry? iconProviderRegistry)
    {
        var principalId = JsonStateReader.GetStringProperty(state, "principal_object_id") ?? string.Empty;
        var roleTemplateId = JsonStateReader.GetStringProperty(state, "role_definition_id") ?? string.Empty;

        var principalName = ResolvePrincipalName(principalId, principalMapper, null);
        var principalSummary = BuildResolvedPrincipalSummary(
            model, "principal_object_id", principalId, principalName, iconProviderRegistry, principalMapper);

        var roleSummary = FormatSummaryId(model, "role_definition_id", roleTemplateId, roleTemplateId, iconProviderRegistry);

        return JoinWithArrows(principalSummary, roleSummary);
    }

    /// <summary>
    /// Builds the summary details for Azure AD delegated permission grant resources.
    /// Shows the service principal and the granted claim values.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="state">The active JSON state.</param>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The summary details.</returns>
    private static DisplayValue BuildDelegatedPermissionGrantSummary(
        ResourceChangeModel model,
        object? state,
        IPrincipalMapper principalMapper,
        IconProviderRegistry? iconProviderRegistry)
    {
        var servicePrincipalId = JsonStateReader.GetStringProperty(state, "service_principal_object_id") ?? string.Empty;
        var resourceId = JsonStateReader.GetStringProperty(state, ResourceObjectIdAttribute) ?? string.Empty;
        var claimValues = JsonStateReader.GetStringArray(state, "claim_values");

        var spName = ResolvePrincipalName(servicePrincipalId, principalMapper, null);
        var spSummary = BuildResolvedPrincipalSummary(
            model, "service_principal_object_id", servicePrincipalId, spName, iconProviderRegistry, principalMapper);

        var claimText = claimValues.Count > 0
            ? FormatSummaryValue(model, "claim_values", string.Join(", ", claimValues), iconProviderRegistry)
            : FormatSummaryValue(model, "claim_values", "(no claims)", iconProviderRegistry);

        var resourceName = ResolvePrincipalName(resourceId, principalMapper, null);
        var resourceSummary = BuildResolvedPrincipalSummary(
            model, ResourceObjectIdAttribute, resourceId, resourceName, iconProviderRegistry, principalMapper);

        return JoinWithArrows(spSummary, claimText, resourceSummary);
    }

    /// <summary>
    /// Builds a resolved principal/resource summary with icon support.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="attributeName">The attribute name for icon resolution.</param>
    /// <param name="objectId">The object ID GUID.</param>
    /// <param name="resolvedName">The resolved display name.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="principalMapper">Mapper that names principals and knows their kind.</param>
    /// <returns>Formatted summary string.</returns>
    private static DisplayValue BuildResolvedPrincipalSummary(
        ResourceChangeModel model,
        string attributeName,
        string objectId,
        string resolvedName,
        IconProviderRegistry? iconProviderRegistry,
        IPrincipalMapper principalMapper)
    {
        if (string.IsNullOrWhiteSpace(resolvedName) || string.IsNullOrWhiteSpace(objectId))
        {
            return FormatSummaryValue(model, attributeName, string.IsNullOrWhiteSpace(objectId) ? "(unknown)" : objectId, iconProviderRegistry);
        }

        if (TryFormatCellName(model, attributeName, objectId, attributeName, iconProviderRegistry, principalMapper) is { } cellName)
        {
            return cellName;
        }

        // An ambiguous ID stays raw like its cell; only the resource's own display name can still name it.
        var ambiguity = SummaryLineIdentity.Ambiguity(model, attributeName, objectId);
        var isNamed = !string.Equals(resolvedName, objectId, System.StringComparison.OrdinalIgnoreCase)
            && (ambiguity is null || principalMapper.GetName(objectId) is null);

        return isNamed
            ? BuildPrincipalSummary(model, attributeName, resolvedName, objectId, iconProviderRegistry, principalMapper)
            : FormatSummaryValue(model, attributeName, objectId, iconProviderRegistry).WithIdentity(ambiguity);
    }

    /// <summary>
    /// Formats a role ID with the name its table cell shows, or with the given text when the cell shows the raw ID.
    /// </summary>
    /// <param name="model">The resource change model providing context.</param>
    /// <param name="attributeName">The attribute that holds the ID.</param>
    /// <param name="id">The ID.</param>
    /// <param name="text">The text for an ID that the cell does not name.</param>
    /// <param name="iconProviderRegistry">The optional icon provider registry.</param>
    /// <returns>The value for the summary line.</returns>
    private static DisplayValue FormatSummaryId(
        ResourceChangeModel model,
        string attributeName,
        string? id,
        string text,
        IconProviderRegistry? iconProviderRegistry)
        => SummaryLineIdentity.TryFormat(model, attributeName, id)
            ?? FormatSummaryValue(model, attributeName, text, iconProviderRegistry).WithIdentity(SummaryLineIdentity.Ambiguity(model, attributeName, id));

    /// <summary>
    /// Joins the principal, the role or claims, and the target with arrows.
    /// </summary>
    /// <param name="values">The values. An empty one keeps its place, so the line shows that something is missing.</param>
    /// <returns>The line.</returns>
    private static DisplayValue JoinWithArrows(params ReadOnlySpan<DisplayValue> values)
    {
        var parts = new List<DisplayPart>(values[0].Parts);
        foreach (var value in values[1..])
        {
            parts.Add(DisplayPart.Plain($" {MemberArrow} "));
            parts.AddRange(value.Parts);
        }

        return new DisplayValue(parts);
    }

    /// <summary>
    /// Resolves an app role ID to a display name using the resolver.
    /// </summary>
    /// <param name="appRoleId">The app role GUID.</param>
    /// <param name="appRoleResolver">The app role resolver.</param>
    /// <returns>The resolved permission name or the raw GUID.</returns>
    private static string ResolveAppRoleName(string? appRoleId, IAppRoleResolver? appRoleResolver)
    {
        if (string.IsNullOrWhiteSpace(appRoleId))
        {
            return string.Empty;
        }

        if (appRoleResolver is null)
        {
            return appRoleId;
        }

        var roleInfo = appRoleResolver.GetAppRole(appRoleId);
        return roleInfo.Name;
    }

    /// <summary>
    /// Resolves a principal/resource object ID to a display name with fallback.
    /// </summary>
    /// <param name="objectId">The object ID GUID.</param>
    /// <param name="principalMapper">The principal mapper.</param>
    /// <param name="computedDisplayName">Computed display name fallback from Terraform state.</param>
    /// <returns>The resolved display name or the raw GUID.</returns>
    private static string ResolvePrincipalName(string? objectId, IPrincipalMapper principalMapper, string? computedDisplayName)
    {
        if (string.IsNullOrWhiteSpace(objectId))
        {
            return string.IsNullOrWhiteSpace(computedDisplayName)
                ? string.Empty
                : computedDisplayName;
        }

        // Try IPrincipalMapper first
        var name = principalMapper.GetName(objectId);
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        // Fall back to computed display name from Terraform state
        if (!string.IsNullOrWhiteSpace(computedDisplayName))
        {
            return computedDisplayName;
        }

        // Fall back to raw GUID
        return objectId;
    }
}
