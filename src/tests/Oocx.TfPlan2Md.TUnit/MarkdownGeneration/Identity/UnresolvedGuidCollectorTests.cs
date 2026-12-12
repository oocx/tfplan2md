using System;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the unresolved GUID collection and the report format.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 6).
/// </summary>
public class UnresolvedGuidCollectorTests
{
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string MsGraph = "registry.terraform.io/microsoft/msgraph";
    private const string RandomUnmapped = "1f1f1f1f-1f1f-4f1f-8f1f-1f1f1f1f1f1f";
    private const string NonRandom = "00000000-0000-0000-0000-00000000abcd";

    [Test]
    public void Collect_RandomUnmappedAndHintedNonRandom_Collected()
    {
        var after = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{RandomUnmapped}}","{{NonRandom}}"] } } } }""";
        var report = Collect(Res(["create"], null, after, address: "msgraph_resource.p", type: "msgraph_resource", provider: MsGraph));

        report.Unresolved.Select(entry => entry.Id).Should().Equal(NonRandom, RandomUnmapped);
        report.Unresolved[0].Paths.Should().Equal("msgraph_resource.p: body.conditions.users.excludeUsers");
    }

    [Test]
    public void Collect_NonRandomWithoutHint_NotConsidered()
    {
        var report = Collect(Res(["create"], null, $$"""{"name":"x","some_setting":"{{NonRandom}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm));

        report.Unresolved.Should().BeEmpty();
    }

    [Test]
    public void Collect_AmbiguousAndOwnIds_Excluded()
    {
        const string shared = "6b6b6b6b-6b6b-4b6b-8b6b-6b6b6b6b6b6b";
        var mapping = $$"""{"users":{"{{shared}}":"Alex"},"servicePrincipals":{"{{shared}}":"Deploy App"} }""";
        var resource = Res(["create"], null, $$"""{"name":"x","object_id":"{{RandomUnmapped}}","owner_reference":"{{shared}}"}""", address: "azuread_group.x", type: "azuread_group", provider: AzureRm);

        var report = Collect(resource, mapping);

        report.Unresolved.Should().BeEmpty();
    }

    [Test]
    public void Collect_MaskedValue_Excluded()
    {
        var resource = Res(["create"], null, $$"""{"name":"x","owner_reference":"{{RandomUnmapped}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm, afterSensitive: """{"owner_reference":true}""");

        Collect(resource).Unresolved.Should().BeEmpty();
    }

    [Test]
    public void Collect_CollectionElement_ReportsCollectionPath()
    {
        var resource = Res(["create"], null, $$"""{"name":"x","reviewers":["{{RandomUnmapped}}"]}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm);

        Collect(resource).Unresolved.Single().Paths.Should().Equal("azurerm_example.x: reviewers");
    }

    /// <summary>
    /// Verifies that an unmapped partner tenant shown in the summary line is collected even when the tenant ID itself
    /// did not change and so has no attribute row.
    /// </summary>
    [Test]
    public void Collect_UnchangedPartnerTenantInSummary_Collected()
    {
        static string State(string access) => $$"""{"url":"policies/crossTenantAccessPolicy/partners","body":{"tenantId":"{{RandomUnmapped}}","accessType":"{{access}}"} }""";
        var resource = Res(["update"], State("blocked"), State("allowed"), address: "msgraph_update_resource.p", type: "msgraph_update_resource", provider: MsGraph);

        Collect(resource).Unresolved.Single().Paths.Should().Equal("msgraph_update_resource.p: body.tenantId");
        Collect(resource, $$"""{"tenants":[{"id":"{{RandomUnmapped}}","displayName":"Fabrikam"}]}""").Unresolved.Should().BeEmpty();
    }

    [Test]
    public void Serialize_SortedLowerCaseUniquePaths()
    {
        var upper = RandomUnmapped.ToUpperInvariant();
        var first = Res(["create"], null, $$"""{"name":"b","owner_reference":"{{upper}}","backup_owner":"{{RandomUnmapped}}"}""", address: "azurerm_example.b", type: "azurerm_example", provider: AzureRm);
        var second = Res(["create"], null, $$"""{"name":"a","owner_reference":"{{RandomUnmapped}}"}""", address: "azurerm_example.a", type: "azurerm_example", provider: AzureRm);

        var json = Collect([first, second]).Serialize();

        json.Should().Be(
            "{\n  \"unresolved\": [\n    {\n      \"id\": \"" + RandomUnmapped + "\",\n      \"paths\": [\n"
            + "        \"azurerm_example.a: owner_reference\",\n"
            + "        \"azurerm_example.b: backup_owner\",\n"
            + "        \"azurerm_example.b: owner_reference\"\n      ]\n    }\n  ]\n}\n");
    }

    /// <summary>
    /// Quotes, backslashes and special characters are escaped like version 1.54.1 escaped them. The expected text is
    /// recorded from its binary.
    /// Related feature: docs/features/170-reduce-binary-size/specification.md (Unresolved GUIDs file).
    /// </summary>
    [Test]
    public void Serialize_QuotesAndNonAsciiText_MatchesRecordedBytes()
    {
        const string address = "a[\"\u00FC<&'+>/\\\\\\\"\\u0001\\t\u007F\u00A0\U0001F600\u2028\uFEFF\uE000`\u4E2D\"]: owner_reference";

        var json = new UnresolvedGuidReport([new UnresolvedGuidEntry("d1111111-1111-4111-8111-111111111111", [address])]).Serialize();

        json.Should().Be(
            "{\n  \"unresolved\": [\n    {\n      \"id\": \"d1111111-1111-4111-8111-111111111111\",\n      \"paths\": [\n"
            + "        \"a[\\\"\u00FC<&'+>/\\\\\\\\\\\\\\\"\\\\u0001\\\\t\\u007F\\u00A0\\uD83D\\uDE00\\u2028\\uFEFF\\uE000`\u4E2D\\\"]: owner_reference\"\n"
            + "      ]\n    }\n  ]\n}\n");
    }

    [Test]
    public void Serialize_Empty_WritesEmptyList()
    {
        new UnresolvedGuidReport([]).Serialize().Should().Be("{\n  \"unresolved\": []\n}\n");
    }

    private static UnresolvedGuidReport Collect(Resource resource, string? mappingJson = null) => Collect([resource], mappingJson);

    private static UnresolvedGuidReport Collect(Resource[] resources, string? mappingJson = null)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        System.IO.File.WriteAllText(path, mappingJson ?? "{}");
        try
        {
            var options = Oocx.TfPlan2Md.CLI.CliParser.Parse(["--principal-mapping", path, "plan.json"]);
            var services = new CompositionRoot(options).ComposeServices();
            var model = services.ModelBuilder.Build(services.Parser.Parse(PlanJson(resources)));
            return new UnresolvedGuidCollector(services.Identity!.Resolver).Collect(model);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
