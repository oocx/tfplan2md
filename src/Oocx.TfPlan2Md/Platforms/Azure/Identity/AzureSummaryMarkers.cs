using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// Returns the legend markers of identities that existing resource summary lines resolve: the summary text stays as it
/// is, and the marker lists the identity in the resource's legend.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3, <c>Summary</c> mode).
/// </summary>
internal static class AzureSummaryMarkers
{
    /// <summary>
    /// Returns the marker of a mapped principal.
    /// </summary>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <param name="principalMapper">The mapper that resolved the principal.</param>
    /// <param name="principalId">The principal ID.</param>
    /// <returns>The marker, or <c>null</c> when the principal is not mapped or resolution is off.</returns>
    internal static string? ForPrincipal(IdentityServices? identity, IPrincipalMapper principalMapper, string? principalId)
    {
        if (identity is not { IsActive: true } || string.IsNullOrWhiteSpace(principalId))
        {
            return null;
        }

        var name = principalMapper.GetName(principalId);
        if (string.IsNullOrWhiteSpace(name) || string.Equals(name, principalId, System.StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var type = principalMapper.TryGetPrincipalType(principalId, out var mappedType) ? mappedType : null;
        return identity.SummaryMarker(principalId.Trim(), name, PrincipalMappingSources.ForType(type));
    }

    /// <summary>
    /// Returns the marker of the role definition on the summary line of the resource a view model factory handles.
    /// </summary>
    /// <param name="context">The factory context, which carries the run's identity services.</param>
    /// <param name="role">The role definition.</param>
    /// <returns>The marker, or <c>null</c> when the role did not resolve or resolution is off.</returns>
    internal static string? ForRole(ApplyViewModelContext context, RoleDefinitionInfo role)
        => ForRole(context.ValueFormatterRegistry?.Identity, role.Name, role.Id, role.Source);

    /// <summary>
    /// Returns the marker of a resolved role definition.
    /// </summary>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <param name="name">The role name.</param>
    /// <param name="roleId">The role definition GUID.</param>
    /// <param name="source">The legend source, or <c>null</c> when the role did not resolve.</param>
    /// <returns>The marker, or <c>null</c> when the role did not resolve or resolution is off.</returns>
    internal static string? ForRole(IdentityServices? identity, string? name, string? roleId, string? source)
        => source is null || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(roleId)
            ? null
            : identity?.SummaryMarker(roleId, name, source);

    /// <summary>
    /// Returns the marker of a Microsoft Graph app role that the built-in catalog names.
    /// </summary>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <param name="appRoleResolver">The resolver, or <c>null</c>.</param>
    /// <param name="appRoleId">The app role ID.</param>
    /// <returns>The marker, or <c>null</c> when the app role did not resolve or resolution is off.</returns>
    internal static string? ForAppRole(IdentityServices? identity, IAppRoleResolver? appRoleResolver, string? appRoleId)
    {
        if (appRoleResolver is null || string.IsNullOrWhiteSpace(appRoleId))
        {
            return null;
        }

        var role = appRoleResolver.GetAppRole(appRoleId);
        return string.Equals(role.Name, role.Id, System.StringComparison.Ordinal)
            ? null
            : ForRole(identity, role.Name, appRoleId.Trim(), IdentitySourceLabels.BuiltIn);
    }
}
