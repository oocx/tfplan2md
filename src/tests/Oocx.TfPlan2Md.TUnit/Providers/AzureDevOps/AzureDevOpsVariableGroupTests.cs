using AwesomeAssertions;
using Oocx.TfPlan2Md.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureDevOps;

/// <summary>
/// Rendering tests verifying attribute completeness for <c>azuredevops_variable_group</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureDevOpsVariableGroupTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that <c>azuredevops_variable_group</c> renders <c>project_id</c>, <c>allow_access</c>,
    /// changed <c>description</c> diffs, large non-secret variable values in <c>Large values</c>,
    /// uncolumned variable and key_vault attributes, masked secrets, and inline actions.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_VariableGroupWithProjectIdLargeValueAndChangedDescription_RendersAll()
    {
        var largeScript = "line-one\nline-two\n" + new string('v', 110);
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azuredevops_variable_group.app",
              "mode": "managed",
              "type": "azuredevops_variable_group",
              "name": "app",
              "provider_name": "registry.terraform.io/microsoft/azuredevops",
              "action_reason": "invoke_action",
              "change": {
                "actions": ["update"],
                "before": {
                  "name": "vg-app",
                  "description": "Old variable group description",
                  "project_id": "11111111-1111-1111-1111-111111111111",
                  "allow_access": false,
                  "key_vault": [
                    {
                      "name": "kv-before",
                      "service_endpoint_id": "22222222-2222-2222-2222-222222222222",
                      "search_depth": "1",
                      "custom_kv_flag": "old-flag"
                    }
                  ],
                  "variable": [
                    {
                      "name": "LONG_CONFIG",
                      "value": "short-before",
                      "custom_var_meta": "alpha"
                    }
                  ],
                  "secret_variable": [
                    {
                      "name": "API_SECRET",
                      "value": "super-secret-before-{{new string('s', 120)}}"
                    }
                  ]
                },
                "after": {
                  "name": "vg-app",
                  "description": "New variable group description",
                  "project_id": "22222222-3333-4444-5555-666666666666",
                  "allow_access": true,
                  "key_vault": [
                    {
                      "name": "kv-after",
                      "service_endpoint_id": "22222222-2222-2222-2222-222222222222",
                      "search_depth": "2",
                      "custom_kv_flag": "new-flag"
                    }
                  ],
                  "variable": [
                    {
                      "name": "LONG_CONFIG",
                      "value": "{{largeScript.Replace("\n", "\\n")}}",
                      "custom_var_meta": "beta"
                    }
                  ],
                  "secret_variable": [
                    {
                      "name": "API_SECRET",
                      "value": "super-secret-after-{{new string('s', 120)}}"
                    }
                  ]
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("project_id");
        markdown.Should().Contain("22222222-3333-4444-5555-666666666666");
        markdown.Should().Contain("allow_access");
        markdown.Should().Contain("Old variable group description");
        markdown.Should().Contain("New variable group description");
        markdown.Should().Contain("kv-before");
        markdown.Should().Contain("kv-after");
        markdown.Should().Contain("custom_kv_flag");
        markdown.Should().Contain("old-flag");
        markdown.Should().Contain("new-flag");
        markdown.Should().Contain("custom_var_meta");
        markdown.Should().Contain("alpha");
        markdown.Should().Contain("beta");
        markdown.Should().Contain("(see Large values)");
        markdown.Should().Contain("Large values:");
        markdown.Should().Contain("line-one");
        markdown.Should().Contain(new string('v', 110));
        markdown.Should().Contain("(sensitive / hidden)");
        markdown.Should().NotContain("super-secret-before");
        markdown.Should().NotContain("super-secret-after");
    }

    /// <summary>
    /// Regression test for #716: Terraform marks the whole <c>variable</c> set sensitive, so generic
    /// name matching is off. Removing a variable from the middle of the set must be summarised by
    /// variable name, like the variables table, not by shifted <c>variable[n]</c> paths.
    /// </summary>
    [Test]
    public void Render_VariableGroupVariableRemovedWithListLevelSensitivity_SummaryNamesRemovedVariable()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-variable-group-variable-removal-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("1\u00A0🔧\u00A0❌\u00A0variable <code>foo</code>");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Regression test for #716: a changed non-variable attribute stays in the summary next to the
    /// name-matched variable entries.
    /// </summary>
    [Test]
    public void Render_VariableGroupDescriptionAndVariablesChangedWithListLevelSensitivity_SummaryKeepsAttributeAndNamesVariables()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-variable-group-variable-mixed-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("3\u00A0🔧\u00A0description, ➕\u00A0variable <code>delta</code>, ❌\u00A0variable <code>foo</code>");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Regression test for #716: a name-matched <c>key_vault</c> list must not turn off the variable summary
    /// for a list-level sensitive <c>variable</c> set; the key vault keeps its name-matched entry.
    /// </summary>
    [Test]
    public void Render_VariableGroupKeyVaultAndVariablesChangedWithListLevelSensitivity_SummaryNamesKeyVaultAndVariables()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-variable-group-key-vault-and-variables-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("key_vault <code>kv-app</code>");
        summary.Should().Contain("➕\u00A0variable <code>delta</code>");
        summary.Should().Contain("❌\u00A0variable <code>foo</code>");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Regression test for #716: a list-level sensitive <c>secret_variable</c> set is summarised by name,
    /// while the name-matched plain <c>variable</c> set keeps its generic entry.
    /// </summary>
    [Test]
    public void Render_VariableGroupSecretVariableRemovedWithListLevelSensitivity_SummaryNamesSecretVariable()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-variable-group-secret-variable-removal-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("🔄\u00A0variable <code>alpha</code>");
        summary.Should().Contain("❌\u00A0secret_variable <code>s2</code>");
        summary.Should().NotContain("variable[");
        markdown.Should().NotContain("s-s2");
    }

    /// <summary>
    /// Returns the resource's <c>&lt;summary&gt;</c> line, so assertions cover the summary and not the variables table.
    /// </summary>
    private static string SummaryLine(string markdown)
        => markdown.Split('\n').Single(line => line.StartsWith("<summary>", StringComparison.Ordinal) && line.Contains("🔧", StringComparison.Ordinal));

    /// <summary>
    /// Parses, builds, and renders an Azure DevOps plan JSON with full provider services.
    /// </summary>
    private string RenderPlan(string planJson, RenderTarget target)
    {
        var plan = _parser.Parse(planJson);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureDevOpsModule());
        var contributions = providerRegistry.CreateContributionSet();

        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: target),
            new ReportModelBuilderServices(
                ProviderRegistry: providerRegistry,
                ProviderContributions: contributions,
                IconProviderRegistry: contributions.CreateIconProviderRegistry())).Build(plan);

        var renderer = new MarkdownRenderer(
            providerRegistry: providerRegistry,
            providerContributions: contributions,
            valueFormatterRegistry: contributions.CreateValueFormatterRegistry(),
            iconProviderRegistry: contributions.CreateIconProviderRegistry());

        return renderer.Render(model);
    }
}
