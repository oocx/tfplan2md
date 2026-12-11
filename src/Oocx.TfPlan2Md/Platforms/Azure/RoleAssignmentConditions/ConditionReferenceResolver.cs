using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Oocx.TfPlan2Md.MarkdownGeneration;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Collects and resolves the GUIDs of a condition. Context comes from the parse tree, so it works
/// for unrecognised conditions too; text that does not parse still lists its GUIDs, unresolved.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 5).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Resolution joins the parse tree, the GUID regex and both Azure resolvers; splitting it further would scatter one rule.")]
internal static partial class ConditionReferenceResolver
{
    /// <summary>Role icon used everywhere tfplan2md shows a role.</summary>
    private const string RoleIcon = "🛡️";

    /// <summary>
    /// Matches a GUID.
    /// </summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    internal static partial Regex GuidPattern();

    /// <summary>
    /// Resolves every GUID in the before and after condition text, each once per resource, so the
    /// <c>--debug</c> list gets one entry per GUID and resource (R7).
    /// </summary>
    /// <param name="before">The before text, or <c>null</c>.</param>
    /// <param name="after">The after text, or <c>null</c>.</param>
    /// <param name="roleResolver">Role resolver (built-in catalog plus mapping-file custom roles).</param>
    /// <param name="principalMapper">Principal mapper from the mapping file.</param>
    /// <param name="resourceAddress">The referencing resource address for diagnostics.</param>
    /// <param name="identity">Identity services that resolve other GUIDs (feature 147), or <c>null</c>.</param>
    /// <returns>The references in order of first appearance.</returns>
    internal static ConditionReferences Resolve(
        string? before,
        string? after,
        IRoleDefinitionResolver roleResolver,
        IPrincipalMapper principalMapper,
        string resourceAddress,
        MarkdownGeneration.Identity.IdentityServices? identity = null)
    {
        var kinds = ConditionReferenceKinds.Collect(before, after);

        var ids = new[] { before, after }
            .Where(text => !string.IsNullOrEmpty(text))
            .SelectMany(text => GuidPattern().Matches(text!).Select(match => match.Value))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var references = ids.Select(id =>
        {
            var kind = kinds.GetValueOrDefault(id, ConditionReferenceKind.Other);
            var name = kind switch
            {
                ConditionReferenceKind.Role => ResolveRole(id, roleResolver, resourceAddress),
                ConditionReferenceKind.Principal => ResolvePrincipal(id, principalMapper, resourceAddress),
                _ => ResolveOther(id, identity),
            };
            return new ConditionReference(id, kind, name);
        }).ToList();

        return new ConditionReferences(references);
    }

    /// <summary>
    /// Resolves a GUID that the condition compares with no known attribute through the generic identity resolver
    /// (no path, so only random GUIDs resolve), unless identity resolution is disabled.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (ABAC conditions).
    /// </summary>
    /// <param name="id">The GUID.</param>
    /// <param name="identity">The identity services, or <c>null</c>.</param>
    /// <returns>The icon and name, or <c>null</c>.</returns>
    private static string? ResolveOther(string id, MarkdownGeneration.Identity.IdentityServices? identity)
    {
        if (identity is not { Enabled: true })
        {
            return null;
        }

        var resolution = identity.Resolver.Resolve(new MarkdownGeneration.Identity.IdentityQuery(id, null, null));
        return resolution is { Status: MarkdownGeneration.Identity.IdentityResolutionStatus.Resolved, Identity: { } resolved }
            ? MarkdownGeneration.Identity.IdentityServices.Label(resolved.Icon, resolved.Name)
            : null;
    }

    /// <summary>
    /// Resolves a role GUID (R1).
    /// </summary>
    /// <param name="id">The GUID.</param>
    /// <param name="roleResolver">The role resolver.</param>
    /// <param name="resourceAddress">The resource address for diagnostics.</param>
    /// <returns>The role name with icon, or <c>null</c> when unknown.</returns>
    private static string? ResolveRole(string id, IRoleDefinitionResolver roleResolver, string resourceAddress)
    {
        var role = roleResolver.GetRoleDefinition(id, null, resourceAddress);
        return string.IsNullOrWhiteSpace(role.Name) || string.Equals(role.Name, id, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"{RoleIcon}{MarkdownHelpers.NonBreakingSpace}{role.Name}";
    }

    /// <summary>
    /// Resolves a principal GUID (R2), with the icon of its mapped type when known.
    /// </summary>
    /// <param name="id">The GUID.</param>
    /// <param name="principalMapper">The principal mapper.</param>
    /// <param name="resourceAddress">The resource address for diagnostics.</param>
    /// <returns>The principal name with icon, or <c>null</c> when unknown.</returns>
    private static string? ResolvePrincipal(string id, IPrincipalMapper principalMapper, string resourceAddress)
    {
        var name = principalMapper.GetName(id, null, resourceAddress);
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var icon = principalMapper.TryGetPrincipalType(id, out var type) ? MarkdownHelpers.GetPrincipalIcon(type) : string.Empty;
        return icon.Length == 0 ? name : $"{icon}{MarkdownHelpers.NonBreakingSpace}{name}";
    }
}
