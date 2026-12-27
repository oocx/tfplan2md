using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Runs the markdown attribute-completeness sweep against the HTML report: every known, non-sensitive leaf value of
/// every valid TestData plan appears in the HTML of its resource, so the HTML report drops nothing the markdown
/// report shows.
/// Related feature: docs/features/171-html-output/specification.md (§2.4 "complete against both formats").
/// </summary>
public class HtmlAttributeCompletenessTests
{
    [Test]
    public void AllTestDataPlans_RenderAllKnownNonSensitiveLeafValuesInHtml()
    {
        var failures = new List<string>();
        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (model, html) = HtmlTestSupport.Render(plan, mappingPath);
            var mappings = mappingPath is null ? null : AzureMappingFileLoader.Load(mappingPath, diagnosticContext: null);
            failures.AddRange(AttributeCompletenessTestSupport.FindUnexpectedMissingLeaves(
                    planName,
                    plan,
                    model,
                    HtmlTestSupport.ResourceTextByAddress(html),
                    mappings,
                    showUnchangedValues: false)
                .Select(f => $"{f.PlanName} | {f.ResourceAddress} | {f.Side}.{f.Path} = '{f.Value}'"));
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    /// <summary>
    /// Every changed value of the plan that covers the AzAPI views is shown: list tables, JSON text bodies, large values,
    /// conditions and output values included.
    /// </summary>
    [Test]
    public void AzApiViews_RenderAllKnownNonSensitiveLeafValues()
    {
        const string planName = "azapi-views-plan.json";
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", planName)));
        var (model, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        var blocks = HtmlTestSupport.ResourceTextByAddress(html);

        // The JSON text body of the network is one leaf of the plan; the report shows the values in it instead.
        AttributeCompletenessTestSupport.FindUnexpectedMissingLeaves(planName, plan, model, blocks, mappings: null, showUnchangedValues: false)
            .Select(f => $"{f.ResourceAddress} | {f.Path}").Should().Equal("azapi_resource.vnet | body");
        string[] inside = ["10.20.0.0/16", "snet-app", "10.20.1.0/24", "Disabled", "snet-data", "10.20.2.0/24", "Enabled"];
        blocks["azapi_resource.vnet"].Should().ContainAll(inside);
    }

    [Test]
    public void ResourceTextByAddress_DroppedValue_FailsTheSweep()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_resource_group.example",
              "mode": "managed",
              "type": "azurerm_resource_group",
              "name": "example",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": { "name": "rg-present", "custom_property": "html-missing-leaf-sentinel-24680" },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;
        var plan = new TerraformPlanParser().Parse(planJson);
        var (model, html) = HtmlTestSupport.Render(plan, mappingPath: null);
        var blocks = HtmlTestSupport.ResourceTextByAddress(html);
        blocks.Should().ContainKey("azurerm_resource_group.example");
        AttributeCompletenessTestSupport.FindUnexpectedMissingLeaves(
                "synthetic.json", plan, model, blocks, mappings: null, showUnchangedValues: false)
            .Should().BeEmpty();
        var dropped = blocks.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Replace("html-missing-leaf-sentinel-24680", "redacted", StringComparison.Ordinal),
            StringComparer.OrdinalIgnoreCase);

        var failures = AttributeCompletenessTestSupport.FindUnexpectedMissingLeaves(
            "synthetic.json", plan, model, dropped, mappings: null, showUnchangedValues: false);

        failures.Should().ContainSingle(f => f.Path == "custom_property");
    }
}
