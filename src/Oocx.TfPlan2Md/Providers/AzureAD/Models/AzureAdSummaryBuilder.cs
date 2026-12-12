using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Models;

/// <summary>
/// Builds summary HTML strings for Azure AD resources.
/// Related feature: docs/features/053-azuread-resources-enhancements/specification.md.
/// </summary>
internal static partial class AzureAdSummaryBuilder
{
    /// <summary>
    /// Arrow separator used in group member summaries.
    /// </summary>
    private const string MemberArrow = "\u2192";

    /// <summary>
    /// Resource type for Azure AD users.
    /// </summary>
    private const string UserResourceType = "azuread_user";

    /// <summary>
    /// Resource type for Azure AD groups.
    /// </summary>
    private const string GroupResourceType = "azuread_group";

    /// <summary>
    /// Resource type for Azure AD groups without members.
    /// </summary>
    private const string GroupWithoutMembersResourceType = "azuread_group_without_members";

    /// <summary>
    /// Resource type for Azure AD group membership changes.
    /// </summary>
    private const string GroupMemberResourceType = "azuread_group_member";

    /// <summary>
    /// Resource type for Azure AD service principals.
    /// </summary>
    private const string ServicePrincipalResourceType = "azuread_service_principal";

    /// <summary>
    /// Resource type for Azure AD invitations.
    /// </summary>
    private const string InvitationResourceType = "azuread_invitation";

    /// <summary>
    /// Member type label for users.
    /// </summary>
    private const string UserMemberType = "User";

    /// <summary>
    /// Member type label for groups.
    /// </summary>
    private const string GroupMemberType = "Group";

    /// <summary>
    /// Member type label for service principals.
    /// </summary>
    private const string ServicePrincipalMemberType = "ServicePrincipal";

    /// <summary>
    /// Member type label for unknown principals.
    /// </summary>
    private const string UnknownMemberType = "Unknown";

    /// <summary>
    /// Builds the summary HTML string for the supplied Azure AD resource change.
    /// </summary>
    /// <param name="model">The resource change model being rendered.</param>
    /// <param name="action">The normalized Terraform action.</param>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="appRoleResolver">Optional resolver for Microsoft Graph app role GUIDs.</param>
    /// <returns>Summary HTML string matching the Azure AD templates.</returns>
    internal static string BuildSummaryHtml(
        ResourceChangeModel model,
        string action,
        IPrincipalMapper principalMapper,
        IconProviderRegistry? iconProviderRegistry,
        IAppRoleResolver? appRoleResolver = null)
    {
        var state = ResourceChangeHelpers.ResolveVisibleState(model, action);
        if (string.Equals(model.Type, UserResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildUserSummaryHtml(model, state, iconProviderRegistry);
        }

        if (string.Equals(model.Type, GroupResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildGroupSummaryHtml(model, state, principalMapper, iconProviderRegistry);
        }

        if (string.Equals(model.Type, GroupWithoutMembersResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildGroupWithoutMembersSummaryHtml(model, state, iconProviderRegistry);
        }

        if (string.Equals(model.Type, GroupMemberResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildGroupMemberSummaryHtml(model, state, principalMapper, iconProviderRegistry);
        }

        if (string.Equals(model.Type, ServicePrincipalResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildServicePrincipalSummaryHtml(model, state, iconProviderRegistry);
        }

        if (string.Equals(model.Type, InvitationResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildInvitationSummaryHtml(model, state, iconProviderRegistry);
        }

        if (string.Equals(model.Type, AppRoleAssignmentResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildAppRoleAssignmentSummaryHtml(model, state, principalMapper, appRoleResolver, iconProviderRegistry);
        }

        if (string.Equals(model.Type, DirectoryRoleAssignmentResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildDirectoryRoleAssignmentSummaryHtml(model, state, principalMapper, iconProviderRegistry);
        }

        if (string.Equals(model.Type, DelegatedPermissionGrantResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return BuildDelegatedPermissionGrantSummaryHtml(model, state, principalMapper, iconProviderRegistry);
        }

        return ResourceSummaryHtmlBuilder.BuildSummaryHtml(model);
    }

    /// <summary>
    /// Builds the summary HTML prefix and appends the detail text.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="detailText">The formatted detail text.</param>
    /// <returns>Summary HTML string.</returns>
    private static string BuildSummaryHtml(ResourceChangeModel model, string detailText)
    {
        var prefix = $"{model.ActionSymbol}{NonBreakingSpace}{model.Type} <b>{FormatCodeSummary(model.NameWithInstanceSuffix)}</b>";
        return $"{prefix} \u2014 {detailText}";
    }

    /// <summary>
    /// Formats a summary value with registry icons when available.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="attributeName">The attribute name to resolve icons for.</param>
    /// <param name="value">The raw value to format.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted summary value.</returns>
    private static string FormatSummaryValue(
        ResourceChangeModel model,
        string attributeName,
        string value,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var icon = ResolveIcon(model, attributeName, value, iconProviderRegistry);
        return string.IsNullOrWhiteSpace(icon)
            ? FormatCodeSummary(value)
            : FormatIconValueSummary($"{icon} {value}");
    }

    /// <summary>
    /// Formats principal summaries with icon support. While identity resolution is active, a name from the mapping file
    /// shows the icon of its kind and no ID, which is in the legend; any other name keeps its ID, because no legend
    /// lists it.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="attributeName">The attribute name used for icon resolution.</param>
    /// <param name="displayName">The resolved display name.</param>
    /// <param name="principalId">The principal identifier.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="principalMapper">Mapper that names principals and knows their kind.</param>
    /// <param name="memberType">Optional member type for icon resolution.</param>
    /// <returns>Formatted principal summary string.</returns>
    private static string BuildPrincipalSummary(
        ResourceChangeModel model,
        string attributeName,
        string displayName,
        string principalId,
        IconProviderRegistry? iconProviderRegistry,
        IPrincipalMapper principalMapper,
        string? memberType = null)
    {
        var iconValue = memberType is null ? displayName : memberType;
        var icon = ResolveIcon(model, attributeName, iconValue, iconProviderRegistry);
        var marker = AzureSummaryMarkers.ForPrincipal(model.ValueFormatterRegistry?.Identity, principalMapper, principalId);
        if (marker is not null && !string.Equals(attributeName, ResourceObjectIdAttribute, StringComparison.Ordinal))
        {
            icon = AzureSummaryMarkers.KindIcon(principalMapper, principalId, icon);
        }

        var label = displayName + marker;
        var formatted = string.IsNullOrWhiteSpace(icon)
            ? FormatCodeSummary(label)
            : FormatIconValueSummary($"{icon} {label}");
        return marker is null ? $"{formatted} ({FormatCodeSummary(principalId)})" : formatted;
    }

    /// <summary>
    /// Formats an ID with the name its table cell shows, so the line and the cell always agree.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Summary lines of existing resource types).
    /// </summary>
    /// <param name="model">The resource change model providing context.</param>
    /// <param name="attributeName">The attribute that holds the ID.</param>
    /// <param name="id">The ID.</param>
    /// <param name="iconAttributeName">The attribute whose icon the line shows when the kind is unknown.</param>
    /// <param name="iconProviderRegistry">The optional icon provider registry.</param>
    /// <param name="principalMapper">The mapper that knows the kind of a principal.</param>
    /// <returns>The HTML code element, or <c>null</c> when the cell does not name the ID.</returns>
    private static string? TryFormatCellName(
        ResourceChangeModel model,
        string attributeName,
        string id,
        string iconAttributeName,
        IconProviderRegistry? iconProviderRegistry,
        IPrincipalMapper principalMapper)
    {
        if (SummaryLineIdentity.Resolve(model, attributeName, id) is not { } name)
        {
            return null;
        }

        // resource_object_id marks the target, not a kind; a mapping without object types does not tell the kind.
        var keepsAttributeIcon = string.Equals(attributeName, ResourceObjectIdAttribute, StringComparison.Ordinal)
            || (principalMapper.GetName(id) is not null && !principalMapper.TryGetPrincipalType(id, out _));
        return keepsAttributeIcon
            ? (name with { Icon = ResolveIcon(model, iconAttributeName, name.Name, iconProviderRegistry) }).ToSummaryHtml()
            : name.ToSummaryHtml();
    }

    /// <summary>
    /// Resolves an icon from the registry for the current resource context.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="attributeName">The attribute name associated with the value.</param>
    /// <param name="value">The value to resolve an icon for.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The resolved icon or an empty string.</returns>
    private static string ResolveIcon(
        ResourceChangeModel model,
        string attributeName,
        string value,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (iconProviderRegistry is null)
        {
            return string.Empty;
        }

        var context = new ServiceResolutionContext(model.ProviderName, model.Type, attributeName, value);
        return iconProviderRegistry.TryGetIcon(context) ?? string.Empty;
    }

    /// <summary>
    /// Resolves member type icons using the group member resource type rules.
    /// Related feature: docs/features/053-azuread-resources-enhancements/specification.md.
    /// </summary>
    /// <param name="model">The resource change model.</param>
    /// <param name="memberType">The member type label.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The resolved icon or an empty string.</returns>
    private static string ResolveMemberTypeIcon(
        ResourceChangeModel model,
        string memberType,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (iconProviderRegistry is null)
        {
            return string.Empty;
        }

        var context = new ServiceResolutionContext(model.ProviderName, GroupMemberResourceType, "member_type", memberType);
        return iconProviderRegistry.TryGetIcon(context) ?? string.Empty;
    }

}
