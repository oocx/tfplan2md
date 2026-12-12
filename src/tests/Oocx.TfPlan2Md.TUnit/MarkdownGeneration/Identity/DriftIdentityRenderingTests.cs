using System;
using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests identity resolution in the drift section: values show icon and name, per-resource entries show the
/// resource's display identity, and each entry with a resolved value carries its own legend.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Drift).
/// </summary>
public class DriftIdentityRenderingTests
{
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string JaneId = "44444444-4444-4444-8444-444444444444";
    private const string SamId = "40404040-4040-4040-8040-404040404040";
    private static readonly string Principals = Path.Combine("TestData", "identity-resolution-principals.json");

    [Test]
    public void Render_CollectionDriftMembers_SamPatelNameOnly()
    {
        var drift = Drift(RenderSample());

        drift.Should().Contain("in this state: <code>👤 Sam Patel</code></summary>");
        drift.Should().Contain("- ➕ <code>👤 Sam Patel</code>");
        drift.Should().NotContain($"<code>{SamId}</code>");
    }

    [Test]
    public void Render_ClassifiedDriftEntry_ShowsDisplayIdentity()
    {
        Drift(RenderSample()).Should().Contain(
            "<code>azuread_group.ca_exclusion</code> — <code>👥 CA Exclusion - Emergency</code> — 1 <code>members</code>");
    }

    [Test]
    public void Render_DriftEntryWithResolvedValue_LegendInsideEntry()
    {
        var drift = Drift(RenderSample());

        var legend = drift.IndexOf("<details><summary>🆔 Identifiers (1)</summary>", StringComparison.Ordinal);
        legend.Should().BeGreaterThan(-1);
        drift.Should().Contain($"| Sam Patel | `{SamId}` | mapping: users |");
        drift[legend..].Should().Contain("</details>\n\n</details>", "the legend closes before the drift entry closes");
    }

    [Test]
    public void Render_ScalarDriftGuid_NameOnly()
    {
        var drift = Drift(RenderScalarDrift(JaneId));

        drift.Should().Contain("<code>👤 Jane Doe</code>");
        drift.Should().Contain($"| Jane Doe | `{JaneId}` | mapping: users |");
    }

    [Test]
    public void Render_DriftEntryWithoutResolvedValue_NoLegend()
    {
        var drift = Drift(RenderScalarDrift("7f7f7f7f-7f7f-4f7f-8f7f-7f7f7f7f7f7f"));

        drift.Should().Contain("<code>7f7f7f7f-7f7f-4f7f-8f7f-7f7f7f7f7f7f</code>");
        drift.Should().NotContain("🆔 Identifiers");
    }

    [Test]
    public void Render_NoResolveGuids_DriftUnchanged()
    {
        var drift = Drift(RenderSample("--no-resolve-guids"));

        drift.Should().Contain($"in this state: <code>{SamId}</code></summary>");
        drift.Should().NotContain("CA Exclusion - Emergency");
        drift.Should().NotContain("🆔 Identifiers");
    }

    private static string RenderSample(params string[] extra)
        => RenderWithCliDefaults(
            File.ReadAllText(Path.Combine("TestData", "identity-resolution-plan.json")),
            ["--hide-metadata", "--principal-mapping", Principals, .. extra]).Markdown;

    private static string RenderScalarDrift(string after)
    {
        var drift = new[]
        {
            Res(["update"], """{"name":"a","owner_reference":"6e6e6e6e-6e6e-4e6e-8e6e-6e6e6e6e6e6e"}""", $$"""{"name":"a","owner_reference":"{{after}}"}""", address: "azurerm_example.a", type: "azurerm_example", provider: AzureRm),
            Res(["update"], """{"name":"b","owner_reference":"6e6e6e6e-6e6e-4e6e-8e6e-6e6e6e6e6e6e"}""", $$"""{"name":"b","owner_reference":"{{after}}"}""", address: "azurerm_example.b", type: "azurerm_example", provider: AzureRm),
        };
        var plan = PlanJson([Res(["no-op"], """{"name":"x"}""", """{"name":"x"}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm)], drift);
        return RenderWithCliDefaults(plan, "--hide-metadata", "--principal-mapping", Principals).Markdown;
    }

    private static string Drift(string markdown)
    {
        var start = markdown.IndexOf("Drift Detected", StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1, "the report has a drift section");
        return markdown[start..];
    }

    /// <summary>
    /// Verifies that a mapped name with a line break cannot split a drift entry's summary line.
    /// </summary>
    [Test]
    public void Value_NameWithLineBreak_StaysOnOneLine()
    {
        var mapping = AzureMappingFileParser.TryParse($$"""{ "users": { "{{JaneId}}": "Jane\r\nDoe\nX" } }""", null)!;
        var formatter = new DriftIdentityFormatter(AzureIdentityServicesFactory.Create(mapping, enabled: true));

        IdentityMarkers.Strip(formatter.Value(JaneId, "owner_reference", "azurerm_example"))
            .Should().Be("<code>👤\u00A0Jane<br/>Doe<br/>X</code>");
    }

    /// <summary>
    /// Verifies that a display identity with a line break cannot split a drift entry's summary line.
    /// </summary>
    [Test]
    public void DisplayIdentity_NameWithLineBreak_StaysOnOneLine()
    {
        var services = AzureIdentityServicesFactory.Create(AzureMappingFileResult.Empty, enabled: true);
        services.Resolver.UsePlanIndex(IdentityTestSupport.BuildIndex(
            PlanJson([Res(["create"], null, """{"display_name":"Team\nA"}""", address: "azuread_group.a", type: "azuread_group")])));

        new DriftIdentityFormatter(services).DisplayIdentity("azuread_group.a")
            .Should().Be(" — <code>👥\u00A0Team<br/>A</code>");
    }
}
