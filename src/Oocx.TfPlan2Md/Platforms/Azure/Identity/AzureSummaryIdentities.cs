using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// Returns the identities behind names that existing resource summary lines resolve. Callers add the reference to the
/// name's part and leave out the ID: the resource's legend lists it, and the line shows it when two objects share the
/// name. Without a reference the ID has no legend row and stays on the line.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Presentation rules).
/// </summary>
internal static class AzureSummaryIdentities
{
    /// <summary>
    /// Returns the identity of a mapped principal.
    /// </summary>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <param name="principalMapper">The mapper that resolved the principal.</param>
    /// <param name="principalId">The principal ID.</param>
    /// <returns>The reference, or <c>null</c> when the principal is not mapped or resolution is off.</returns>
    internal static DisplayIdentityReference? ForPrincipal(IdentityServices? identity, IPrincipalMapper principalMapper, string? principalId)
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
        return identity.NameReference(principalId.Trim(), name, PrincipalMappingSources.ForType(type));
    }

    /// <summary>
    /// Returns the icon of a principal's mapped kind, so a summary line shows the same icon as the table cell.
    /// </summary>
    /// <param name="principalMapper">The mapper that resolved the principal.</param>
    /// <param name="principalId">The principal ID.</param>
    /// <param name="fallback">The icon to use when the mapping does not tell the kind.</param>
    /// <returns>The icon.</returns>
    internal static string KindIcon(IPrincipalMapper principalMapper, string principalId, string fallback)
        => principalMapper.TryGetPrincipalType(principalId, out var type)
            && MarkdownGeneration.MarkdownHelpers.GetPrincipalIcon(type) is { Length: > 0 } icon
                ? icon
                : fallback;

    /// <summary>
    /// Returns the identity of the role definition on the summary line of the resource a view model factory handles.
    /// </summary>
    /// <param name="context">The factory context, which carries the run's identity services.</param>
    /// <param name="role">The role definition.</param>
    /// <returns>The reference, or <c>null</c> when the role did not resolve or resolution is off.</returns>
    internal static DisplayIdentityReference? ForRole(ApplyViewModelContext context, RoleDefinitionInfo role)
        => ForRole(context.ValueFormatterRegistry?.Identity, role.Name, role.Id, role.Source);

    /// <summary>
    /// Returns the identity of a resolved role definition.
    /// </summary>
    /// <param name="identity">The run's identity services, or <c>null</c>.</param>
    /// <param name="name">The role name.</param>
    /// <param name="roleId">The role definition GUID.</param>
    /// <param name="source">The legend source, or <c>null</c> when the role did not resolve.</param>
    /// <returns>The reference, or <c>null</c> when the role did not resolve or resolution is off.</returns>
    internal static DisplayIdentityReference? ForRole(IdentityServices? identity, string? name, string? roleId, string? source)
        => source is null || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(roleId)
            ? null
            : identity?.NameReference(roleId, name, source);
}
