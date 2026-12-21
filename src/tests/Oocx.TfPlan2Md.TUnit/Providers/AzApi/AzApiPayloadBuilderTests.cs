using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzApi;

/// <summary>
/// Tests the format-neutral model of an AzAPI payload: which rows become tables or groups, that no row is lost, and how
/// JSON text is read.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
public class AzApiPayloadBuilderTests
{
    [Test]
    public void Build_ListOfSimpleObjects_IsATableWithoutThePropertiesPrefix()
    {
        var payload = Body("""{ "properties": { "rules": [{ "name": "a", "properties": { "port": 1 } }, { "name": "b", "properties": { "port": 2 } }] } }""");

        payload.Tables.Should().ContainSingle();
        payload.Tables[0].Path.Should().Be("rules");
        payload.Tables[0].ByName.Should().BeTrue();
        payload.Tables[0].Table.Columns.Select(column => column.Header).Should().Equal("port");
        payload.Groups.Should().BeEmpty();
    }

    [Test]
    [Arguments("""{ "list": [{ "name": "a", "nested": [{ "x": 1 }] }, { "name": "b", "x": 1, "y": 2 }] }""", "a nested list of objects")]
    [Arguments("""{ "list": [{ "name": "a", "x": 1 }] }""", "too few values")]
    [Arguments("""{ "list": [{ "name": "a", "a.b": 1, "c": 2 }] }""", "a property name with a path character")]
    [Arguments("""{ "list": [{ "name": "a", "c1": 1, "c2": 1, "c3": 1, "c4": 1, "c5": 1, "c6": 1, "c7": 1, "c8": 1 }] }""", "too many columns")]
    public void Build_ListThatIsNoSimpleTable_KeepsEveryRow(string body, string reason)
    {
        var change = Change(body);

        var payload = AzApiPayloadBuilder.Build(change, change, "body");

        payload.Tables.Should().BeEmpty(because: reason);
        var shown = payload.Groups.SelectMany(group => group.Rows).Select(row => row.Row).ToList();
        change.AttributeChanges.Where(row => row.Name.StartsWith("body", StringComparison.Ordinal) && !row.Name.EndsWith(".name", StringComparison.Ordinal))
            .Should().OnlyContain(row => shown.Contains(row), because: "the rows stay");
    }

    [Test]
    public void Build_ThreeRowsWithASharedPath_FormAGroup()
    {
        var payload = Body("""{ "properties": { "enabled": true, "network": { "a": 1, "b": 2, "c": { "d": 3 } } } }""");

        payload.Groups.Select(group => group.Path).Should().Equal(null, "network");
        payload.Groups[1].Rows.Select(row => row.Path).Should().Equal("a", "b", "c.d");
    }

    [Test]
    public void Build_SamePathWithAndWithoutPropertiesPrefix_KeepsThePrefix()
    {
        var payload = Body("""{ "sku": "outer", "properties": { "sku": "inner" } }""");

        payload.Groups.SelectMany(group => group.Rows).Select(row => row.Path).Should().BeEquivalentTo("sku", "properties.sku");
    }

    [Test]
    public void Expand_JsonText_ReadsLikeAnObject()
    {
        const string body = """{ "properties": { "a": 1, "list": [{ "name": "x", "v": true, "w": "z" }] } }""";
        var change = Change(JsonSerializer.Serialize(body));

        var expanded = AzApiJsonTextExpander.Expand(change, ["body", "output"], ignoreAzureIdCaseChanges: true, includeUnchanged: false);
        var payload = AzApiPayloadBuilder.Build(expanded, change, "body");

        expanded.AttributeChanges.Select(row => row.Name).Should().Contain("body.properties.a").And.NotContain("body");
        payload.Claimed.Should().ContainSingle(row => row.Name == "body", because: "the report's own row is the one shown");
        payload.Tables.Should().ContainSingle(table => !table.ByName);
    }

    [Test]
    [Arguments("\"not json\"")]
    [Arguments("\"[1, 2]\"")]
    [Arguments("{ \"a\": 1 }")]
    public void Expand_AnythingElse_ReturnsTheResourceItself(string body)
    {
        var change = Change(body);

        AzApiJsonTextExpander.Expand(change, ["body"], ignoreAzureIdCaseChanges: true, includeUnchanged: false).Should().BeSameAs(change);
    }

    [Test]
    [Arguments("a[0].b", 1, 4)]
    [Arguments("a[\"x].y\"].b", 1, 9)]
    [Arguments("a[0", 1, -1)]
    [Arguments("a[\"x", 1, -1)]
    public void End_BracketedKey_ReturnsThePositionAfterIt(string path, int open, int expected)
        => AzApiPayloadBuilder.End(path, open).Should().Be(expected);

    /// <summary>Builds the body payload of a created resource.</summary>
    private static AzApiPayload Body(string body)
    {
        var change = Change(body);
        return AzApiPayloadBuilder.Build(change, change, "body");
    }

    /// <summary>Builds the model of a created <c>azapi_resource</c>.</summary>
    private static ResourceChangeModel Change(string body)
    {
        var plan = new TerraformPlanParser().Parse($$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azapi_resource.x",
                  "mode": "managed",
                  "type": "azapi_resource",
                  "name": "x",
                  "provider_name": "registry.terraform.io/azure/azapi",
                  "change": { "actions": ["create"], "before": null, "after": { "type": "Microsoft.Web/sites@2024-04-01", "name": "x", "body": {{body}} }, "after_unknown": {}, "before_sensitive": false, "after_sensitive": {} }
                }
              ]
            }
            """);
        return HtmlTestSupport.Render(plan, mappingPath: null).Model.Changes.Single();
    }
}
