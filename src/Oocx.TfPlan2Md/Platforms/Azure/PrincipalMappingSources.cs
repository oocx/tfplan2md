using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Maps a principal type from the mapping file to the legend source label of its section.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (decision R3).
/// </summary>
internal static class PrincipalMappingSources
{
    /// <summary>
    /// Returns the legend source of a principal mapping entry.
    /// </summary>
    /// <param name="principalType">The principal type (<c>User</c>, <c>Group</c>, <c>ServicePrincipal</c>), or <c>null</c> for the flat format.</param>
    /// <returns>The source label.</returns>
    internal static string ForType(string? principalType) => principalType switch
    {
        "User" => IdentitySourceLabels.Mapping("users"),
        "Group" => IdentitySourceLabels.Mapping("groups"),
        "ServicePrincipal" => IdentitySourceLabels.Mapping("servicePrincipals"),
        _ => IdentitySourceLabels.Mapping("principals"),
    };
}
