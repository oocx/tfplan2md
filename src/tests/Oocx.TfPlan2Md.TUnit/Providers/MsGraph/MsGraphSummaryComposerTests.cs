using System;
using System.Collections.Generic;
using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Providers.MsGraph;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.Providers.MsGraph;

/// <summary>
/// Tests the msgraph summary line additions: kind, Conditional Access state and cross-tenant partner tenant.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
/// </summary>
public class MsGraphSummaryComposerTests
{
    private const string CaUrl = "identity/conditionalAccess/policies";
    private const string PartnerUrl = "policies/crossTenantAccessPolicy/partners";
    private const string TenantId = "33333333-3333-4333-8333-333333333333";

    [Test]
    [Arguments("enabled", "🟢 On")]
    [Arguments("enabledForReportingButNotEnforced", "🧪 Report-only")]
    [Arguments("disabled", "⚪ Off")]
    public void Compose_StateValues_OnReportOnlyOff(string state, string expected)
    {
        var parts = Compose("create", [], State(CaUrl, ("body.state", state)));

        parts.Lead.Should().Be("<code>🔐 CA policy</code>");
        parts.Trail.Should().Be($"<code>{expected}</code>");
    }

    [Test]
    public void Compose_StateChanged_ShowsTransition()
    {
        var parts = Compose(
            "update",
            State(CaUrl, ("body.state", "enabledForReportingButNotEnforced")),
            State(CaUrl, ("body.state", "enabled")));

        parts.Trail.Should().Be("<code>🧪 Report-only → 🟢 On</code>");
    }

    [Test]
    public void Compose_Delete_ShowsPriorState()
    {
        var parts = Compose("delete", State(CaUrl, ("body.state", "disabled")), []);

        parts.Lead.Should().Be("<code>🔐 CA policy</code>");
        parts.Trail.Should().Be("<code>⚪ Off</code>");
    }

    /// <summary>
    /// Verifies that a <c>forget</c> (a removed block with <c>destroy = false</c>) reads the prior state like a delete.
    /// </summary>
    [Test]
    public void Compose_Forget_ShowsPriorState()
    {
        Compose("forget", State(CaUrl, ("body.state", "disabled")), []).Trail.Should().Be("<code>⚪\u00A0Off</code>");

        var partner = Compose("forget", State(PartnerUrl, ("body.tenantId", TenantId)), [], CreateIdentity(enabled: true));
        IdentityMarkers.Strip(partner.Lead!).Should().Be("<code>🤝\u00A0Cross-tenant partner</code> <code>🏢\u00A0Fabrikam Ltd</code>");
        partner.TenantId.Should().Be(TenantId);
    }

    [Test]
    public void Compose_UnknownOrMaskedState_Omitted()
    {
        Compose("create", [], State(CaUrl)).Trail.Should().BeNull("an unknown state is absent from the after state");
        Compose("create", [], State(CaUrl, ("body.state", SensitiveValueTokens.Create()))).Trail.Should().BeNull();
    }

    [Test]
    public void Compose_OtherStateValue_AsWritten()
    {
        Compose("create", [], State(CaUrl, ("body.state", "paused"))).Trail.Should().Be("<code>paused</code>");
    }

    [Test]
    public void Compose_OtherUrl_NoKindNoState()
    {
        var parts = Compose("create", [], State("users", ("body.state", "enabled")));

        parts.Lead.Should().BeNull();
        parts.Trail.Should().BeNull();
    }

    [Test]
    public void Compose_CrossTenantMappedTenant_ShowsTenantName()
    {
        var identity = CreateIdentity(enabled: true);

        var parts = Compose("update", [], State(PartnerUrl, ("body.tenantId", TenantId)), identity);

        IdentityMarkers.Strip(parts.Lead!).Should().Be("<code>🤝 Cross-tenant partner</code> <code>🏢 Fabrikam Ltd</code>");
        IdentityMarkers.ContainsAny(parts.Lead).Should().BeTrue("the tenant is listed in the legend");
    }

    [Test]
    public void Compose_CrossTenantUnmappedTenant_ShowsFullId()
    {
        const string unmapped = "4f4f4f4f-4f4f-4f4f-8f4f-4f4f4f4f4f4f";
        var parts = Compose("update", [], State(PartnerUrl, ("body.tenantId", unmapped)), CreateIdentity(enabled: true));

        parts.Lead.Should().Be($"<code>🤝 Cross-tenant partner</code> <code>🏢 {unmapped}</code>");
    }

    [Test]
    public void Compose_ResolutionDisabled_ShowsFullIdKeepsKindAndName()
    {
        var parts = Compose("update", [], State(PartnerUrl, ("body.tenantId", TenantId)), CreateIdentity(enabled: false));
        parts.Lead.Should().Be($"<code>🤝 Cross-tenant partner</code> <code>🏢 {TenantId}</code>");

        var after = """{"url":"identity/conditionalAccess/policies","body":{"displayName":"Block legacy","state":"enabled"}}""";
        var markdown = RenderWithCliDefaults(
            PlanJson([Res(["create"], null, after, address: "msgraph_resource.p", type: "msgraph_resource", provider: "registry.terraform.io/microsoft/msgraph")]),
            "--no-resolve-guids").Markdown;
        markdown.Should().Contain("— <code>🔐 CA policy</code> <code>Block legacy</code> <code>🟢 On</code></summary>");
    }

    private static (string? Lead, string? Trail, string? TenantId) Compose(
        string action,
        Dictionary<string, string?> before,
        Dictionary<string, string?> after,
        IdentityServices? identity = null)
    {
        var parts = MsGraphSummaryComposer.Compose("msgraph_resource", action, before, after, identity);
        return (Write(parts.Lead), Write(parts.Trail), parts.TenantId);

        string? Write(DisplayValue? value) => value is null ? null : DisplayValueMarkdown.Summary(value, identity?.Markers);
    }

    private static Dictionary<string, string?> State(string url, params (string Key, string Value)[] values)
    {
        var state = new Dictionary<string, string?>(StringComparer.Ordinal) { ["url"] = url };
        foreach (var (key, value) in values)
        {
            state[key] = value;
        }

        return state;
    }

    private static IdentityServices CreateIdentity(bool enabled)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, $$"""{"tenants":[{"id":"{{TenantId}}","displayName":"Fabrikam Ltd"}]}""");
        try
        {
            return AzureIdentityServicesFactory.Create(AzureMappingFileLoader.Load(path, diagnosticContext: null), enabled);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
