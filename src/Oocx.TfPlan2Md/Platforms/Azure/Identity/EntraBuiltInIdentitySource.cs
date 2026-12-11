using System.Collections.Frozen;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// The built-in identity catalogs: Microsoft Entra role templates, first-party applications, authentication
/// strengths, Conditional Access keywords, Azure RBAC built-in roles and Microsoft Graph application permissions.
/// </summary>
/// <remarks>
/// Random (version 4) IDs carry the source <c>built-in</c>; well-known non-random IDs, which only resolve under a
/// path hint, carry <c>built-in (path hint)</c>.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 5).
/// </remarks>
internal sealed class EntraBuiltInIdentitySource : IIdentitySource
{
    /// <summary>Azure RBAC built-in roles.</summary>
    private readonly FrozenDictionary<string, string> _rbacRoles;

    /// <summary>Microsoft Graph application permissions.</summary>
    private readonly FrozenDictionary<string, string> _graphPermissions;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntraBuiltInIdentitySource"/> class.
    /// </summary>
    /// <param name="rbacRoles">Azure RBAC built-in roles by GUID.</param>
    /// <param name="graphPermissions">Microsoft Graph application permissions by GUID.</param>
    internal EntraBuiltInIdentitySource(FrozenDictionary<string, string> rbacRoles, FrozenDictionary<string, string> graphPermissions)
    {
        _rbacRoles = rbacRoles;
        _graphPermissions = graphPermissions;
    }

    /// <summary>Gets the shared instance over the embedded catalogs.</summary>
    internal static EntraBuiltInIdentitySource Default { get; } = new(AzureRoleDefinitionsRegistry.Load(), MicrosoftGraphAppRolesRegistry.Load());

    /// <inheritdoc/>
    public IReadOnlyList<IdentityCandidate> Find(string value)
    {
        if (!GenericIdentityResolver.IsGuid(value))
        {
            return EntraWellKnownIdentities.FindKeyword(value);
        }

        var source = GenericIdentityResolver.IsRandomGuid(value) ? IdentitySourceLabels.BuiltIn : IdentitySourceLabels.BuiltInPathHint;
        var result = new List<IdentityCandidate>();
        Add(result, EntraIdentityCatalogs.RoleTemplates, value, IdentityIcons.Role, source, IdentityCategory.DirectoryRoles);
        Add(result, EntraIdentityCatalogs.FirstPartyApplications, value, IdentityIcons.Application, source, IdentityCategory.Applications);
        Add(result, EntraWellKnownIdentities.AuthenticationStrengths, value, IdentityIcons.AuthenticationStrength, source, IdentityCategory.AuthenticationStrengths);
        Add(result, _rbacRoles, value, IdentityIcons.Role, source, IdentityCategory.None);
        Add(result, _graphPermissions, value, IdentityIcons.Role, source, IdentityCategory.None);
        return result;
    }

    /// <summary>
    /// Adds the candidate of one catalog when it knows the value.
    /// </summary>
    private static void Add(List<IdentityCandidate> result, IReadOnlyDictionary<string, string> catalog, string value, string icon, string source, IdentityCategory category)
    {
        if (catalog.TryGetValue(value, out var name))
        {
            result.Add(new IdentityCandidate(name, icon, source, category));
        }
    }
}
