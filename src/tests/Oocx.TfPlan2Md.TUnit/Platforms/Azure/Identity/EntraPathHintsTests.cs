using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.Identity;

/// <summary>
/// Tests the Microsoft Entra path hint table and keywords.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Path hints).
/// </summary>
public class EntraPathHintsTests
{
    [Test]
    [Arguments("body.conditions.users.includeUsers[0]", IdentityCategory.Users)]
    [Arguments("body.conditions.users.excludeGroups[2]", IdentityCategory.Groups)]
    [Arguments("body.conditions.users.includeRoles[0]", IdentityCategory.DirectoryRoles)]
    [Arguments("body.conditions.applications.includeApplications[0]", IdentityCategory.Applications)]
    [Arguments("body.conditions.locations.excludeLocations[0]", IdentityCategory.NamedLocations)]
    [Arguments("body.grantControls.authenticationStrength.id", (int)IdentityCategory.AuthenticationStrengths)]
    [Arguments("body.tenantId", (int)IdentityCategory.Tenants)]
    [Arguments("tenant_id", (int)IdentityCategory.Tenants)]
    [Arguments("body.description", (int)IdentityCategory.None)]
    [Arguments("body.conditions.clientAppTypes[0]", IdentityCategory.None)]
    [Arguments(null, (int)IdentityCategory.None)]
    public void GetCategory_GraphPaths_ReturnCategory(string? path, int expected)
        => EntraPathHints.Instance.GetCategory(path).Should().Be((IdentityCategory)expected);

    [Test]
    [Arguments("conditions[0].users[0].included_users[0]", IdentityCategory.Users)]
    [Arguments("conditions[0].users[0].excluded_groups[0]", IdentityCategory.Groups)]
    [Arguments("conditions[0].users[0].included_roles[0]", IdentityCategory.DirectoryRoles)]
    [Arguments("conditions[0].applications[0].included_applications[0]", IdentityCategory.Applications)]
    [Arguments("conditions[0].locations[0].included_locations[0]", IdentityCategory.NamedLocations)]
    [Arguments("grant_controls[0].authentication_strength_policy_id", IdentityCategory.AuthenticationStrengths)]
    public void GetCategory_SnakeCasePaths_MatchGraphCounterparts(string path, int expected)
        => EntraPathHints.Instance.GetCategory(path).Should().Be((IdentityCategory)expected);

    [Test]
    [Arguments("All", (int)IdentityCategory.Users, "All users")]
    [Arguments("None", (int)IdentityCategory.Users, "None")]
    [Arguments("GuestsOrExternalUsers", (int)IdentityCategory.Users, "All guest and external users")]
    [Arguments("All", (int)IdentityCategory.Applications, "All cloud apps")]
    [Arguments("None", (int)IdentityCategory.Applications, "None")]
    [Arguments("Office365", (int)IdentityCategory.Applications, "Office 365")]
    [Arguments("MicrosoftAdminPortals", (int)IdentityCategory.Applications, "Microsoft Admin Portals")]
    [Arguments("All", (int)IdentityCategory.NamedLocations, "Any location")]
    [Arguments("AllTrusted", (int)IdentityCategory.NamedLocations, "All trusted locations")]
    public void Keyword_AllUnderIncludeUsers_ReturnsAllUsers(string keyword, int category, string expected)
    {
        EntraWellKnownIdentities.FindKeyword(keyword)
            .Should().ContainSingle(candidate => candidate.Category == (IdentityCategory)category)
            .Which.Name.Should().Be(expected);
    }
}
