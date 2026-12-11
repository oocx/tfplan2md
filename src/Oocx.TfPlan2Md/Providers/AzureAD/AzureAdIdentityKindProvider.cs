using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Providers.AzureAD;

/// <summary>
/// Identity kinds of azuread resources for the plan index.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md.
/// </summary>
internal sealed class AzureAdIdentityKindProvider : IIdentityKindProvider
{
    /// <inheritdoc/>
    public IdentityKind? GetKind(string resourceType, JsonElement? state) => resourceType switch
    {
        "azuread_user" => new IdentityKind(IdentityIcons.User, IdentityCategory.Users),
        "azuread_group" => new IdentityKind(IdentityIcons.Group, IdentityCategory.Groups),
        "azuread_application" or "azuread_application_registration" => new IdentityKind(IdentityIcons.Application, IdentityCategory.Applications),
        "azuread_service_principal" => new IdentityKind(IdentityIcons.Application, IdentityCategory.None),
        "azuread_named_location" => new IdentityKind(IdentityIcons.NamedLocation, IdentityCategory.NamedLocations),
        "azuread_directory_role" or "azuread_custom_directory_role" => new IdentityKind(IdentityIcons.Role, IdentityCategory.DirectoryRoles),
        "azuread_authentication_strength_policy" => new IdentityKind(IdentityIcons.AuthenticationStrength, IdentityCategory.AuthenticationStrengths),
        _ => null,
    };
}
