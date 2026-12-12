using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Providers.MsGraph;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.MsGraph;

/// <summary>
/// Tests the msgraph URL to object kind mapping.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
/// </summary>
public class MsGraphObjectKindsTests
{
    [Test]
    [Arguments("identity/conditionalAccess/policies", "🔐 CA policy")]
    [Arguments("/identity/conditionalAccess/policies/6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b", "🔐 CA policy")]
    [Arguments("identity/conditionalAccess/namedLocations", "📍 Named location")]
    [Arguments("beta/identity/conditionalAccess/namedLocations/abc", "📍 Named location")]
    [Arguments("policies/crossTenantAccessPolicy/partners", "🤝 Cross-tenant partner")]
    [Arguments("policies/crossTenantAccessPolicy/partners/6c1f2a3b-4d5e-4f60-8a7b-9c0d1e2f3a4b", "🤝 Cross-tenant partner")]
    [Arguments("GROUPS", "👥 Group")]
    [Arguments("v1.0/groups/1a2b", "👥 Group")]
    [Arguments("applications", "💻 Application")]
    [Arguments("applications/1a2b", "💻 Application")]
    [Arguments("servicePrincipals", "💻 Service principal")]
    [Arguments("servicePrincipals/1a2b", "💻 Service principal")]
    [Arguments("roleManagement/directory/roleAssignments", "🛡️ Directory role assignment")]
    [Arguments("roleManagement/directory/roleAssignments/x", "🛡️ Directory role assignment")]
    public void Resolve_SevenUrls_ReturnKind(string url, string expected)
        => MsGraphObjectKinds.Resolve(url)!.Text.Should().Be(ReplaceFirstSpace(expected));

    private static string ReplaceFirstSpace(string text)
    {
        var index = text.IndexOf(' ', System.StringComparison.Ordinal);
        return text[..index] + "\u00A0" + text[(index + 1)..];
    }

    [Test]
    [Arguments("users")]
    [Arguments("groups/1a2b/members/$ref")]
    [Arguments("identity/conditionalAccess")]
    [Arguments("")]
    [Arguments(null)]
    public void Resolve_OtherUrl_NoKind(string? url)
        => MsGraphObjectKinds.Resolve(url).Should().BeNull();

    [Test]
    [Arguments("msgraph_resource", true)]
    [Arguments("msgraph_update_resource", true)]
    [Arguments("msgraph_resource_action", false)]
    public void GetKind_ResourceType_KindForResourcesWithObjectUrl(string resourceType, bool expected)
    {
        using var state = JsonDocument.Parse("""{ "url": "groups/1a2b" }""");

        var kind = new MsGraphIdentityKindProvider().GetKind(resourceType, state.RootElement);

        (kind is not null).Should().Be(expected);
        (kind?.Category ?? IdentityCategory.Groups).Should().Be(IdentityCategory.Groups);
    }
}
