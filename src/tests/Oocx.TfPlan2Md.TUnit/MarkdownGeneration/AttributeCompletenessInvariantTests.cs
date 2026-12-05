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
        var (model, _, mappings) = RenderWithCliPipeline(plan, mappingPath: null);
        const string truncatedMarkdown = "Only rg-present was rendered here.";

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
