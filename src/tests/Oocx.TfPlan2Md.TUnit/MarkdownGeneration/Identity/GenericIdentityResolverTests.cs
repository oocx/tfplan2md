using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity.IdentityTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the resolution rules of <see cref="GenericIdentityResolver"/> with in-memory sources.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Resolution rules).
/// </summary>
public class GenericIdentityResolverTests
{
    private static readonly IdentityCandidate Jane = new("Jane Doe", IdentityIcons.User, "mapping: users", IdentityCategory.Users);
    private static readonly IdentityCandidate JaneSp = new("jane-spn", IdentityIcons.Application, "mapping: servicePrincipals", IdentityCategory.None);
    private static readonly IdentityCandidate Phishing = new("Phishing-resistant MFA", IdentityIcons.AuthenticationStrength, IdentitySourceLabels.BuiltInPathHint, IdentityCategory.AuthenticationStrengths);

    private static string PlanWithGroups(params (string Address, string Name, string Id)[] groups)
    {
        var changes = string.Join(",", groups.Select(group => $$"""
            {
              "address": "{{group.Address}}", "mode": "managed", "type": "azuread_group", "name": "{{group.Address.Split('.')[1]}}",
              "provider_name": "registry.terraform.io/hashicorp/azuread",
              "change": { "actions": ["no-op"], "before": { "display_name": "{{group.Name}}", "object_id": "{{group.Id}}", "id": "{{group.Id}}" },
                          "after": { "display_name": "{{group.Name}}", "object_id": "{{group.Id}}", "id": "{{group.Id}}" }, "after_unknown": {} }
            }
            """));
        return $$"""{ "format_version": "1.2", "terraform_version": "1.9.0", "resource_changes": [ {{changes}} ] }""";
    }

    [Test]
    public void Resolve_RandomGuidInUsersSection_ReturnsUserIdentity()
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane))]);

        var result = resolver.Resolve(new IdentityQuery(JaneId, "body.anything", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.Resolved);
        result.Identity!.Name.Should().Be("Jane Doe");
        result.Identity.Source.Should().Be("mapping: users");
    }

    [Test]
    public void Resolve_GuidInMappingAndPlan_UsesMapping()
    {
        var resolver = CreateResolver(mapping: [new ListSource((GroupId, new IdentityCandidate("Mapped Team", IdentityIcons.Group, "mapping: groups", IdentityCategory.Groups)))]);
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.platform", "Platform Team", GroupId))));

        var result = resolver.Resolve(new IdentityQuery(GroupId, "members", "azuread_group_member"));

        result.Identity!.Name.Should().Be("Mapped Team");
    }

    [Test]
    public void Resolve_GuidInMappingAndBuiltIn_UsesMapping()
    {
        var builtIn = new IdentityCandidate("Global Administrator", IdentityIcons.Role, IdentitySourceLabels.BuiltIn, IdentityCategory.DirectoryRoles);
        var mapped = new IdentityCandidate("Our Global Admins", IdentityIcons.Role, "mapping: directoryRoles", IdentityCategory.DirectoryRoles);
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, mapped))], builtIn: [new ListSource((JaneId, builtIn))]);

        var result = resolver.Resolve(new IdentityQuery(JaneId, "includeRoles[0]", null));

        result.Identity!.Name.Should().Be("Our Global Admins");
    }

    [Test]
    public void Resolve_PhishingResistantIdUnderAuthStrengthPath_ResolvesWithPathHintSource()
    {
        var resolver = CreateResolver(builtIn: [new ListSource((PhishingResistantId, Phishing))]);

        var result = resolver.Resolve(new IdentityQuery(PhishingResistantId, "body.grantControls.authenticationStrength.id", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.Resolved);
        result.Identity!.Source.Should().Be("built-in (path hint)");
    }

    [Test]
    public void Resolve_PhishingResistantIdInUnhintedPath_NotEligible()
    {
        var resolver = CreateResolver(builtIn: [new ListSource((PhishingResistantId, Phishing))]);

        var result = resolver.Resolve(new IdentityQuery(PhishingResistantId, "body.description", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.NotEligible);
    }

    [Test]
    public void Resolve_AllUnderClientAppTypes_NotEligible()
    {
        var keyword = new IdentityCandidate("All users", null, IdentitySourceLabels.BuiltInKeyword, IdentityCategory.Users);
        var resolver = CreateResolver(builtIn: [new ListSource(("All", keyword))]);

        resolver.Resolve(new IdentityQuery("all", "body.conditions.clientAppTypes[0]", "msgraph_resource")).Status.Should().Be(IdentityResolutionStatus.NotEligible);
        resolver.Resolve(new IdentityQuery("All", "body.conditions.users.includeUsers[0]", "msgraph_resource")).Identity!.Name.Should().Be("All users");
    }

    [Test]
    public void Resolve_DirectoryRoleMappingForBuiltInTemplate_UsesMappingName()
        => Resolve_GuidInMappingAndBuiltIn_UsesMapping();

    [Test]
    public void Resolve_ApplicationMappingForFirstPartyApp_UsesMappingName()
    {
        const string office = "00000003-0000-0ff1-ce00-000000000000";
        var builtIn = new IdentityCandidate("Office 365 SharePoint Online", IdentityIcons.Application, IdentitySourceLabels.BuiltInPathHint, IdentityCategory.Applications);
        var mapped = new IdentityCandidate("SharePoint", IdentityIcons.Application, "mapping: applications", IdentityCategory.Applications);
        var resolver = CreateResolver(mapping: [new ListSource((office, mapped))], builtIn: [new ListSource((office, builtIn))]);

        var result = resolver.Resolve(new IdentityQuery(office, "body.conditions.applications.includeApplications[0]", "msgraph_resource"));

        result.Identity!.Name.Should().Be("SharePoint");
    }

    [Test]
    public void Resolve_GuidInRolesSectionUnderIncludeRoles_NotTreatedAsDirectoryRole()
    {
        const string wellKnown = "00000000-0000-0000-0000-0000000000aa";
        var rbac = new IdentityCandidate("Custom RBAC", IdentityIcons.Role, "mapping: roles", IdentityCategory.None);
        var resolver = CreateResolver(mapping: [new ListSource((wellKnown, rbac))]);

        var result = resolver.Resolve(new IdentityQuery(wellKnown, "body.conditions.users.includeRoles[0]", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.Unresolved);
    }

    [Test]
    public void Resolve_GuidInUsersAndServicePrincipals_ReturnsAmbiguousWithTwoCandidates()
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane)), new ListSource((JaneId, JaneSp))]);

        var result = resolver.Resolve(new IdentityQuery(JaneId, "body.owner", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.Ambiguous);
        result.Candidates.Select(candidate => candidate.Source).Should().Equal("mapping: users (ambiguous)", "mapping: servicePrincipals (ambiguous)");
    }

    [Test]
    public void Resolve_AmbiguousGuidUnderUsersHint_ResolvesUser()
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane)), new ListSource((JaneId, JaneSp))]);

        var result = resolver.Resolve(new IdentityQuery(JaneId, "body.conditions.users.includeUsers[0]", "msgraph_resource"));

        result.Identity!.Name.Should().Be("Jane Doe");
    }

    [Test]
    public void Resolve_UpperCaseGuid_Resolves()
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane))]);

        var result = resolver.Resolve(new IdentityQuery(JaneId.ToUpperInvariant(), "principal", null));

        result.Status.Should().Be(IdentityResolutionStatus.Resolved);
        result.Id.Should().Be(JaneId.ToUpperInvariant());
    }

    [Test]
    [Arguments("hello")]
    [Arguments("6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4")]
    [Arguments("6c1f2a3b4d5e4f608a7b9c0d1e2f3a4b")]
    [Arguments("/subscriptions/6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b/resourceGroups/rg")]
    [Arguments("owner is 6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b today")]
    [Arguments("https://example.com/6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b")]
    public void Resolve_NonEligibleValues_NotEligible(string value)
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane))]);

        resolver.Resolve(new IdentityQuery(value, "principal", null)).Status.Should().Be(IdentityResolutionStatus.NotEligible);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    [Arguments("(known after apply)")]
    public void Resolve_EmptyOrPlaceholder_NotEligible(string? value)
    {
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, Jane))]);

        resolver.Resolve(new IdentityQuery(value, "body.conditions.users.includeUsers[0]", null)).Status.Should().Be(IdentityResolutionStatus.NotEligible);
    }

    [Test]
    public void Resolve_GlobalAdministratorUnderRoleDefinitionId_ResolvesBuiltIn()
    {
        const string globalAdmin = "62e90394-69f5-4237-9190-012177145e10";
        var candidate = new IdentityCandidate("Global Administrator", IdentityIcons.Role, IdentitySourceLabels.BuiltIn, IdentityCategory.DirectoryRoles);
        var resolver = CreateResolver(builtIn: [new ListSource((globalAdmin, candidate))]);

        var result = resolver.Resolve(new IdentityQuery(globalAdmin, "role_definition_id", "azuread_directory_role_assignment"));

        result.Identity!.Name.Should().Be("Global Administrator");
        result.Identity.Source.Should().Be("built-in");
    }

    [Test]
    public void Resolve_RbacBuiltInRoleInArbitraryAttribute_Resolves()
    {
        const string reader = "acdd72a7-3385-48ef-bd42-f606fba81ae7";
        var candidate = new IdentityCandidate("Reader", IdentityIcons.Role, IdentitySourceLabels.BuiltIn, IdentityCategory.None);
        var resolver = CreateResolver(builtIn: [new ListSource((reader, candidate))]);

        resolver.Resolve(new IdentityQuery(reader, "tags.role", "azurerm_resource_group")).Identity!.Name.Should().Be("Reader");
    }

    [Test]
    public void Resolve_GraphAppPermissionInArbitraryAttribute_Resolves()
    {
        const string userRead = "df021288-bdef-4463-88db-98f22de89214";
        var candidate = new IdentityCandidate("User.Read.All", IdentityIcons.Role, IdentitySourceLabels.BuiltIn, IdentityCategory.None);
        var resolver = CreateResolver(builtIn: [new ListSource((userRead, candidate))]);

        resolver.Resolve(new IdentityQuery(userRead, "body.appRoleId", "msgraph_resource")).Identity!.Name.Should().Be("User.Read.All");
    }

    [Test]
    public void Resolve_OwnObjectIdOfSameResourceType_ExcludesSelf()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.platform", "Platform Team", GroupId))));

        resolver.Resolve(new IdentityQuery(GroupId, "object_id", "azuread_group")).Status.Should().Be(IdentityResolutionStatus.Unresolved);
        resolver.Resolve(new IdentityQuery(GroupId, "id", "azuread_group")).Status.Should().Be(IdentityResolutionStatus.Unresolved);
        resolver.Resolve(new IdentityQuery(GroupId, "group_object_id", "azuread_group_member")).Identity!.Name.Should().Be("Platform Team");
    }

    [Test]
    public void Resolve_GuidOfPlanGroup_ResolvesWithPlanSource()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.platform", "Platform Team", GroupId))));

        var result = resolver.Resolve(new IdentityQuery(GroupId, "body.members[0]", "msgraph_resource"));

        result.Identity!.Source.Should().Be("plan: azuread_group.platform");
        result.Identity.Icon.Should().Be(IdentityIcons.Group);
    }

    [Test]
    public void Resolve_PlanCandidatesDisagree_Ambiguous()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.a", "Team A", GroupId), ("azuread_group.b", "Team B", GroupId))));

        resolver.Resolve(new IdentityQuery(GroupId, "body.x", "msgraph_resource")).Status.Should().Be(IdentityResolutionStatus.Ambiguous);
    }

    [Test]
    public void Resolve_PlanCandidatesAgree_Resolved()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.a", "Team", GroupId), ("azuread_group.b", "Team", GroupId))));

        var result = resolver.Resolve(new IdentityQuery(GroupId, "body.x", "msgraph_resource"));

        result.Status.Should().Be(IdentityResolutionStatus.Resolved);
        result.Identity!.Source.Should().Be("plan: azuread_group.a");
    }

    [Test]
    public void Resolve_TenantAlsoManagementGroupUnderTenantId_ResolvesTenant()
    {
        var tenant = new IdentityCandidate("Contoso", IdentityIcons.Tenant, "mapping: tenants", IdentityCategory.Tenants);
        var managementGroup = new IdentityCandidate("Tenant Root Group", IdentityIcons.ManagementGroup, "mapping: managementGroups", IdentityCategory.None);
        var resolver = CreateResolver(mapping: [new ListSource((JaneId, managementGroup)), new ListSource((JaneId, tenant))]);

        resolver.Resolve(new IdentityQuery(JaneId, "tenant_id", "azurerm_key_vault")).Identity!.Name.Should().Be("Contoso");
    }

    [Test]
    public void Resolve_AfterPlanReload_UsesNewPlanIndex()
    {
        var resolver = CreateResolver();
        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.a", "First", GroupId))));
        resolver.Resolve(new IdentityQuery(GroupId, "body.x", "msgraph_resource")).Identity!.Name.Should().Be("First");

        resolver.UsePlanIndex(BuildIndex(PlanWithGroups(("azuread_group.b", "Second", GroupId))));

        resolver.Resolve(new IdentityQuery(GroupId, "body.x", "msgraph_resource")).Identity!.Name.Should().Be("Second");
    }
}
