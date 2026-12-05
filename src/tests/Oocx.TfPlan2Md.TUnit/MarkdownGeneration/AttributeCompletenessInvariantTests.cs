using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.AttributeCompletenessTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Automated completeness invariant tests verifying that no known, non-sensitive attribute leaf
/// in any Terraform plan fixture is silently dropped by custom or generic renderers.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
public class AttributeCompletenessInvariantTests
{
    /// <summary>
    /// Verifies that every known, non-sensitive changed/active leaf across all valid TestData plans renders under default CLI options.
    /// </summary>
    [Test]
    public void AllTestDataPlans_DefaultOptions_RenderAllKnownNonSensitiveLeafValues()
    {
        var failures = RunInvariantSweep(showUnchangedValues: false, renderTargetArgs: []);
        FormatFailureMessage(failures).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that every known, non-sensitive leaf across all valid TestData plans renders when <c>--show-unchanged-values</c> is active.
    /// </summary>
    [Test]
    public void AllTestDataPlans_ShowUnchangedValues_RenderAllKnownNonSensitiveLeafValues()
    {
        var failures = RunInvariantSweep(showUnchangedValues: true, renderTargetArgs: ["--show-unchanged-values"]);
        FormatFailureMessage(failures).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that every known, non-sensitive leaf across all valid TestData plans renders when <c>--render-target github</c> is active.
    /// </summary>
    [Test]
    public void AllTestDataPlans_GitHubRenderTarget_RenderAllKnownNonSensitiveLeafValues()
    {
        var failures = RunInvariantSweep(showUnchangedValues: false, renderTargetArgs: ["--render-target", "github"]);
        FormatFailureMessage(failures).Should().BeEmpty();
    }

    /// <summary>
    /// Proves that an unexpected dropped leaf is rejected rather than silently swallowed by the suppression allowlist.
    /// </summary>
    [Test]
    public void SuppressionAllowlist_UnexpectedMissingLeaf_FailsInvariant()
    {
        const string missingPlanJson = """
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
                "after": {
                  "name": "rg-present",
                  "dropped_custom_property": "unexpected-missing-leaf-sentinel-98765"
                },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(missingPlanJson);
        var (model, markdown, mappings) = RenderWithCliPipeline(plan, mappingPath: null);
        var truncatedMarkdown = markdown.Replace(
            "unexpected-missing-leaf-sentinel-98765",
            "redacted-unrelated-text",
            StringComparison.Ordinal);

        var failures = FindUnexpectedMissingLeaves(
            "synthetic-drop.json",
            plan,
            model,
            truncatedMarkdown,
            mappings,
            showUnchangedValues: false);

        failures.Should().ContainSingle(f =>
            f.Path == "dropped_custom_property"
            && f.Value == "unexpected-missing-leaf-sentinel-98765");
    }

    /// <summary>
    /// Proves that dropping a value on one resource fails the invariant even when the exact same
    /// value, region, and shared Azure resource ID also appear in another resource in the same report.
    /// </summary>
    [Test]
    public void SuppressionAllowlist_DroppedValuePresentInAnotherResource_FailsInvariant()
    {
        const string sharedPlanJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_resource_group.first",
              "mode": "managed",
              "type": "azurerm_resource_group",
              "name": "first",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "name": "rg-first",
                  "location": "westeurope",
                  "shared_note": "shared-across-resources-token",
                  "parent_scope": "/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg-shared/providers/Microsoft.Storage/storageAccounts/stshared"
                },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            },
            {
              "address": "azurerm_resource_group.second",
              "mode": "managed",
              "type": "azurerm_resource_group",
              "name": "second",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "name": "rg-second",
                  "location": "westeurope",
                  "shared_note": "shared-across-resources-token",
                  "parent_scope": "/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg-shared/providers/Microsoft.Storage/storageAccounts/stshared"
                },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(sharedPlanJson);
        var (model, markdown, mappings) = RenderWithCliPipeline(plan, mappingPath: null);

        // Mutate ONLY the second resource's <details> block while preserving all values in the first resource.
        var secondStart = markdown.IndexOf("<b><code>second</code></b>", StringComparison.Ordinal);
        secondStart.Should().BeGreaterThan(0);
        var firstHalf = markdown[..secondStart];
        var secondHalf = markdown[secondStart..]
            .Replace("shared-across-resources-token", "redacted-token", StringComparison.Ordinal)
            .Replace("westeurope", "redacted-region", StringComparison.Ordinal)
            .Replace("stshared", "redacted-storage", StringComparison.Ordinal);
        var mutatedMarkdown = firstHalf + secondHalf;

        var failures = FindUnexpectedMissingLeaves(
            "shared-value-drop.json",
            plan,
            model,
            mutatedMarkdown,
            mappings,
            showUnchangedValues: false);

        failures.Should().Contain(f =>
            f.ResourceAddress == "azurerm_resource_group.second"
            && f.Path == "shared_note"
            && f.Value == "shared-across-resources-token");
        failures.Should().Contain(f =>
            f.ResourceAddress == "azurerm_resource_group.second"
            && f.Path == "location"
            && f.Value == "westeurope");
        failures.Should().Contain(f =>
            f.ResourceAddress == "azurerm_resource_group.second"
            && f.Path == "parent_scope"
            && f.Value.Contains("stshared", StringComparison.Ordinal));
        failures.Should().NotContain(f => f.ResourceAddress == "azurerm_resource_group.first");
    }

    private static List<MissingLeafFailure> RunInvariantSweep(bool showUnchangedValues, string[] renderTargetArgs)
    {
        var allFailures = new List<MissingLeafFailure>();
        foreach (var (_, planName, plan, mappingPath) in LoadValidTestPlans())
        {
            var (model, markdown, mappings) = RenderWithCliPipeline(plan, mappingPath, renderTargetArgs);
            var failures = FindUnexpectedMissingLeaves(
                planName,
                plan,
                model,
                markdown,
                mappings,
                showUnchangedValues);
            allFailures.AddRange(failures);
        }

        return allFailures;
    }

    private static string FormatFailureMessage(List<MissingLeafFailure> failures)
    {
        if (failures.Count == 0)
        {
            return string.Empty;
        }

        var lines = new List<string>(failures.Count);
        foreach (var failure in failures)
        {
            lines.Add($"{failure.PlanName} | {failure.ResourceAddress} ({failure.ResourceType}) | {failure.Side}.{failure.Path} = '{failure.Value}'");
        }

        return string.Join('\n', lines);
    }
}
