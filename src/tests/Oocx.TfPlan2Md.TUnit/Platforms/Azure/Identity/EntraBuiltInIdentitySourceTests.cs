using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.Identity;

/// <summary>
/// Tests the built-in identity catalogs.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Built-in sources).
/// </summary>
public class EntraBuiltInIdentitySourceTests
{
    [Test]
    [Arguments("00000000-0000-0000-0000-000000000002", "Multifactor authentication")]
    [Arguments("00000000-0000-0000-0000-000000000003", "Passwordless MFA")]
    [Arguments("00000000-0000-0000-0000-000000000004", "Phishing-resistant MFA")]
    public void Find_ThreeAuthenticationStrengths_ResolveUnderHint(string id, string name)
    {
        var resolver = new GenericIdentityResolver([], [EntraBuiltInIdentitySource.Default], EntraPathHints.Instance);

        var result = resolver.Resolve(new IdentityQuery(id, "body.grantControls.authenticationStrength.id", "msgraph_resource"));

        result.Identity!.Name.Should().Be(name);
        result.Identity.Icon.Should().Be("🔑");
        result.Identity.Source.Should().Be("built-in (path hint)");
    }

    [Test]
    [Arguments("62e90394-69f5-4237-9190-012177145e10", "Global Administrator")]
    [Arguments("194ae4cb-b126-40b2-bd5b-6091b380977d", "Security Administrator")]
    [Arguments("d29b2b05-8046-44ba-8758-1e26182fcf32", "Directory Synchronization Accounts")]
    public void Find_NamedRoleTemplates_Resolve(string id, string name)
    {
        var candidate = EntraBuiltInIdentitySource.Default.Find(id).Single(item => item.Category == IdentityCategory.DirectoryRoles);

        candidate.Name.Should().Be(name);
        candidate.Icon.Should().Be("🛡️");
        candidate.Source.Should().Be("built-in");
    }

    [Test]
    [Arguments("00000003-0000-0000-c000-000000000000", "Microsoft Graph")]
    [Arguments("797f4846-ba00-4fd7-ba43-dac1f8f63013", "Windows Azure Service Management API")]
    [Arguments("00000002-0000-0ff1-ce00-000000000000", "Office 365 Exchange Online")]
    [Arguments("c44b4083-3bb0-49c1-b47d-974e53cbdf3c", "Azure Portal")]
    public void Find_FourNamedFirstPartyApplications_Resolve(string id, string name)
    {
        var resolver = new GenericIdentityResolver([], [EntraBuiltInIdentitySource.Default], EntraPathHints.Instance);

        var result = resolver.Resolve(new IdentityQuery(id, "body.conditions.applications.includeApplications[0]", "msgraph_resource"));

        result.Identity!.Name.Should().Be(name);
        result.Identity.Icon.Should().Be("💻");
    }

    [Test]
    public void Catalogs_LoadFromEmbeddedResources_ContainAtLeast120RolesAnd20Apps()
    {
        EntraIdentityCatalogs.RoleTemplates.Count.Should().BeGreaterThanOrEqualTo(120);
        EntraIdentityCatalogs.FirstPartyApplications.Count.Should().BeGreaterThanOrEqualTo(20);
    }

    [Test]
    public void Find_RbacBuiltInRole_ResolvesWithoutCategory()
    {
        var candidate = EntraBuiltInIdentitySource.Default.Find("acdd72a7-3385-48ef-bd42-f606fba81ae7").Single();

        candidate.Name.Should().Be("Reader");
        candidate.Category.Should().Be(IdentityCategory.None);
    }
}
