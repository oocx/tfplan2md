using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests that outputs and drift show formatted values and resolved names like the markdown report, and that a hidden
/// value stays hidden together with the name it resolves to.
/// Related feature: docs/features/171-html-output/specification.md (§2.4, R7).
/// </summary>
public class HtmlOutputsAndDriftTests
{
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzureAd = "registry.terraform.io/hashicorp/azuread";
    private const string JaneId = "44444444-4444-4444-8444-444444444444";
    private const string SecretId = "45454545-4545-4545-8545-454545454545";
    private const string OtherSecretId = "47474747-4747-4747-8747-474747474747";
    private const string TwinId = "46464646-4646-4646-8646-464646464646";
    private const string UnmappedId = "6e6e6e6e-6e6e-4e6e-8e6e-6e6e6e6e6e6e";
    private const string Mapping = $$"""{"users":{"{{JaneId}}":"Jane Doe","{{TwinId}}":"Jane Doe","{{SecretId}}":"SENTINEL-171-NAME","{{OtherSecretId}}":"SENTINEL-171-OTHER"} }""";

    [Test]
    public void Output_ShowsIconsReadableResourceIdAndName()
    {
        const string vault = "/subscriptions/d1828a48-1111-2222-3333-123456789abc/resourceGroups/rg-security/providers/Microsoft.KeyVault/vaults/kv-prod-001";
        const string admin = "aabbccdd-1234-5678-9012-aabbccddeeff";
        var plan = File.ReadAllText(Path.Combine("TestData", "outputs-with-azure-ids-plan.json"));

        var html = Section("outputs", Render(plan, mapping: $$"""{"users":{"{{admin}}":"Jane Admin"} }"""));

        html.Should().Contain("Key Vault <code>🆔\u00A0kv-prod-001</code>");
        html.Should().Contain($"👤\u00A0Jane Admin ({admin})</code>", because: "outputs have no legend, so the ID stays next to the name, as in markdown");
        html.Should().Contain($"data-copy>{vault}</code>", because: "the full ID stays reachable");
    }

    [Test]
    public void MaskedOutput_ShowsNeitherValueNorName()
    {
        var html = Outputs($$"""
            {
              "principal_id":{{Output($"\"{SecretId}\"", sensitive: "true")}},
              "object_id":{{Output($$"""{"owner":"{{SecretId}}"}""", sensitive: """{"owner":true}""")}},
              "user_id":{"actions":["delete"],"before":"{{SecretId}}","after":null,"after_unknown":false,"before_sensitive":true,"after_sensitive":false}
            }
            """);

        html.Should().Contain("(sensitive value)").And.NotContain(SecretId).And.NotContain("SENTINEL-171");
    }

    [Test]
    public void ScalarDrift_ShowsNameLegendAndNoButtonInTheSummary()
    {
        var entry = Drift(Example(UnmappedId, JaneId));

        entry.Should().Contain($"<code>{UnmappedId}</code> → <code>👤\u00A0Jane Doe</code></summary>", because: "a button in a summary line would compete with its own click");
        entry.Should().Contain($"<tr><td>Jane Doe</td><td><code>{JaneId}</code></td><td>mapping: users</td></tr>");
    }

    [Test]
    public void Drift_SameNameIds_ShowTheirIds()
    {
        var entry = Drift(Example(TwinId, JaneId));

        entry.Should().Contain($"👤\u00A0Jane Doe ({TwinId})</code>").And.Contain($"👤\u00A0Jane Doe ({JaneId})</code>");
    }

    [Test]
    public void CollectionDrift_ShowsResourceNameAndMemberNames()
    {
        var entry = Drift(Group($"[\"{UnmappedId}\"]", $"[\"{UnmappedId}\",\"{JaneId}\"]"));

        entry.Should().Contain("<code>azuread_group.ops</code> — <code>👥\u00A0Ops Team</code> — ");
        entry.Should().MatchRegex("aria-label=\"👤\u00A0Jane Doe, show ID\"><code>👤\u00A0Jane Doe</code></button>");
        entry.Should().Contain("🆔\u00A0Identifiers (1)");
    }

    [Test]
    public void Drift_WithoutGuidResolution_ShowsIds()
        => Drift(Example(UnmappedId, JaneId), "--no-resolve-guids").Should().Contain($"<code>{JaneId}</code>").And.NotContain("Jane Doe");

    /// <summary>
    /// Verifies that a drifted value marked on either side hides the value and the name it resolves to.
    /// </summary>
    /// <param name="beforeSensitive">The marks of the state before.</param>
    /// <param name="afterSensitive">The marks of the state after.</param>
    [Test]
    [Arguments(true, true)]
    [Arguments(true, false)]
    [Arguments(false, true)]
    public void MaskedDrift_HidesOnlyTheMarkedSide(bool beforeSensitive, bool afterSensitive)
    {
        var scalar = Example(beforeSensitive ? SecretId : UnmappedId, afterSensitive ? OtherSecretId : JaneId) with
        {
            BeforeSensitive = beforeSensitive ? """{"owner_reference":true}""" : null,
            AfterSensitive = afterSensitive ? """{"owner_reference":true}""" : null,
        };
        var collection = Group(Members(beforeSensitive ? SecretId : UnmappedId), Members(afterSensitive ? OtherSecretId : JaneId)) with
        {
            BeforeSensitive = beforeSensitive ? """{"members":true}""" : null,
            AfterSensitive = afterSensitive ? """{"members":true}""" : null,
        };

        foreach (var html in new[] { Drift(scalar), Drift(collection) })
        {
            html.Should().Contain("(sensitive)").And.NotContain(SecretId).And.NotContain(OtherSecretId).And.NotContain("SENTINEL-171");
            html.Contains(UnmappedId, StringComparison.Ordinal).Should().Be(!beforeSensitive, because: "a side without a mark stays visible");
            html.Contains("Jane Doe", StringComparison.Ordinal).Should().Be(!afterSensitive, because: "a side without a mark stays visible");
        }

        static string Members(string id) => $"[\"{id}\"]";
    }

    /// <summary>A name that is sensitive after the drift is hidden; one that is no longer sensitive is visible.</summary>
    [Test]
    public void MaskedNameOfADriftedResource_IsNotShown()
    {
        var group = Group($"[\"{UnmappedId}\"]", $"[\"{JaneId}\"]", "SENTINEL-171-GROUP") with { AfterSensitive = """{"display_name":true}""" };
        Drift(group).Should().Contain("azuread_group.ops").And.NotContain("SENTINEL-171");

        var opened = Group($"[\"{UnmappedId}\"]", $"[\"{JaneId}\"]", "Former secret") with { BeforeSensitive = """{"display_name":true}""" };
        Drift(opened).Should().Contain("Former secret");
    }

    private static string Output(string after, string sensitive = "false")
        => $$"""{"actions":["create"],"before":null,"after":{{after}},"after_unknown":false,"before_sensitive":false,"after_sensitive":{{sensitive}} }""";

    private static Resource Example(string before, string after)
        => Res(["update"], $$"""{"name":"a","owner_reference":"{{before}}"}""", $$"""{"name":"a","owner_reference":"{{after}}"}""", address: "azurerm_example.a", type: "azurerm_example", provider: AzureRm);

    private static Resource Group(string before, string after, string name = "Ops Team")
        => Res(["update"], $$"""{"display_name":"{{name}}","members":{{before}} }""", $$"""{"display_name":"{{name}}","members":{{after}} }""", address: "azuread_group.ops", type: "azuread_group", provider: AzureAd);

    private static string Outputs(string outputChanges) => Section("outputs", Render(PlanJson([Unchanged()], outputChanges: outputChanges)));

    private static string Drift(Resource drift, params string[] extraArgs) => Section("drift", Render(PlanJson([Unchanged()], [drift]), extraArgs));

    private static Resource Unchanged()
        => Res(["no-op"], """{"name":"x"}""", """{"name":"x"}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm);

    /// <summary>
    /// Renders a plan with the test mapping. The whole report is checked for hidden values, not only the section.
    /// </summary>
    private static string Render(string planJson, string[]? extraArgs = null, string mapping = Mapping)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-171-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, mapping);
        try
        {
            var html = HtmlTestSupport.Render(new TerraformPlanParser().Parse(planJson), path, extraArgs ?? []).Html;
            html.Should().NotContain("SENTINEL-171").And.NotContain(SecretId).And.NotContain(OtherSecretId);
            return html;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Section(string name, string html)
    {
        var start = html.IndexOf($"<section class=\"{name}\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0, because: $"the report has a section {name}");
        return html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
    }
}
