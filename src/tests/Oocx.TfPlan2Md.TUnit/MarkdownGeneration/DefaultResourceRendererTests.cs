using System.Collections.Frozen;
using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Unit tests for <see cref="MarkdownGeneration.Rendering.DefaultResourceRenderer"/> large-value and hook composition behavior.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
public class DefaultResourceRendererTests
{
    /// <summary>
    /// Verifies that when one unmapped &gt;100-character descriptor pushes a collection into Large values,
    /// mapped sibling descriptors still render their resolved display names inside the fenced text block without raw backticks.
    /// </summary>
    [Test]
    public void RenderLargeCollection_MixedMappedAndLongUnmappedItems_FormatsMappedLeaves()
    {
        const string mappedMember = "aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTY2NjY2NjY2NjY2Ng";
        const string unmappedMember = "aad.VW5tYXBwZWREZXNjcmlwdG9yVmVyeUxvbmdJZGVudGlmaWVyRXhjZWVkaW5nT25lSHVuZHJlZENoYXJhY3RlcnNMZW5ndGhUZXN0MTIz";

        var module = new AzureDevOpsModule(
            azdoUserMapper: new AzdoUserMapper(
                new Dictionary<string, string>
                {
                    [mappedMember] = "Alice Johnson"
                }.ToFrozenDictionary(),
                diagnostics: null));

        var registry = new ProviderRegistry();
        registry.RegisterProvider(module);
        var contributions = registry.CreateContributionSet();

        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azuredevops_group_membership.team",
              "module_address": null,
              "mode": "managed",
              "type": "azuredevops_group_membership",
              "name": "team",
              "provider_name": "registry.terraform.io/microsoft/azuredevops",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "members": [
                    "{{mappedMember}}",
                    "{{unmappedMember}}"
                  ]
                },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(planJson);
        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(),
            new ReportModelBuilderServices(
                ProviderRegistry: registry,
                ProviderContributions: contributions)).Build(plan);

        var markdown = new MarkdownRenderer(
            providerRegistry: registry,
            providerContributions: contributions).Render(model);

        markdown.Should().Contain("Large values: members");
        markdown.Should().Contain($"```text\n👤\u00A0Alice Johnson ({mappedMember})\n{unmappedMember}\n```");
        markdown.Should().NotContain($"`👤\u00A0Alice Johnson ({mappedMember})`");
    }

    /// <summary>
    /// Verifies that <see cref="DefaultResourceRendererOptions"/> hooks customize summary, auto-open state,
    /// pre-table sections, context-aware path exclusion, additional sections, and no-changes suppression while
    /// rendering unexcluded attributes through the standard path.
    /// </summary>
    [Test]
    public void Render_WithCompositionOptions_AppliesHooksAndPreservesUnexcludedAttributes()
    {
        var options = new DefaultResourceRendererOptions
        {
            ResolveSummary = (model, _) => $"{model.ActionSymbol}\u00A0{model.Type} <b><code>{model.Name}</code></b> — Custom",
            ShouldOpenDetails = (_, _) => true,
            RenderPreTableSection = (w, _, _) =>
            {
                w.Paragraph("**PreTable:** metadata");
                w.BlankLine();
            },
            RenderAdditionalSection = (w, _, _) => w.Paragraph("**Additional:** custom block"),
            ExcludePath = (model, _, path) => string.Equals(model.Action, "create", StringComparison.Ordinal)
                && string.Equals(path, "consumed_attr", StringComparison.Ordinal),
            SuppressNoChangesMessage = (_, _) => true
        };

        var renderer = new DefaultResourceRenderer(options);
        var writer = new MarkdownWriter();
        var change = new ResourceChangeModel
        {
            Address = "example_resource.demo",
            Type = "example_resource",
            Name = "demo",
            ProviderName = "registry.terraform.io/hashicorp/example",
            Action = "create",
            ActionSymbol = "➕",
            AttributeChanges =
            [
                new AttributeChangeModel { Name = "consumed_attr", After = "handled-elsewhere" },
                new AttributeChangeModel { Name = "extra_attr", After = "visible-in-table" },
                new AttributeChangeModel { Name = "large_attr", After = new string('x', 120), IsLarge = true }
            ]
        };

        var context = new RenderContext(
            showSensitive: false,
            showUnchangedValues: false,
            ignoreAzureIdCaseChanges: false,
            renderTarget: RenderTarget.GitHub,
            detailsDisplayMode: DetailsDisplayMode.Auto);

        renderer.Render(writer, change, context);
        var markdown = writer.Build();

        markdown.Should().Contain("<details open style=");
        markdown.Should().Contain("<summary>➕\u00A0example_resource <b><code>demo</code></b> — Custom</summary>");
        markdown.Should().Contain("**PreTable:** metadata");
        markdown.Should().Contain("| extra_attr | `visible-in-table` |");
        markdown.Should().NotContain("consumed_attr");
        markdown.Should().Contain("**Additional:** custom block");
        markdown.Should().Contain("<summary>Large values: large_attr (1 line, 1 change)</summary>");
        markdown.Should().NotContain("_No attribute changes._");

        var preTableIdx = markdown.IndexOf("**PreTable:**", StringComparison.Ordinal);
        var tableIdx = markdown.IndexOf("| Attribute | Value |", StringComparison.Ordinal);
        var additionalIdx = markdown.IndexOf("**Additional:**", StringComparison.Ordinal);
        preTableIdx.Should().BeLessThan(tableIdx);
        tableIdx.Should().BeLessThan(additionalIdx);
    }

    /// <summary>
    /// Verifies that <see cref="MarkdownHelpers.FormatLargeValue"/> resolves a single-line Azure Resource ID
    /// when a large-attribute change includes both a resolvable ID and an unresolvable long string.
    /// </summary>
    [Test]
    public void Render_LargeScalarUpdateWithResolvableScope_AppliesFormatterWithoutMarkdownBackticks()
    {
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        var contributions = registry.CreateContributionSet();
        var valueFormatterRegistry = contributions.CreateValueFormatterRegistry();
        var iconProviderRegistry = contributions.CreateIconProviderRegistry();

        const string beforeScope = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-app/providers/Microsoft.Storage/storageAccounts/stapp";
        var afterLongText = new string('z', 120);

        var renderer = new DefaultResourceRenderer();
        var writer = new MarkdownWriter();
        var change = new ResourceChangeModel
        {
            Address = "azurerm_test.example",
            Type = "azurerm_test",
            Name = "example",
            ProviderName = "registry.terraform.io/hashicorp/azurerm",
            Action = "update",
            ActionSymbol = "🔄",
            AttributeChanges =
            [
                new AttributeChangeModel
                {
                    Name = "target",
                    Before = beforeScope,
                    After = afterLongText,
                    IsLarge = true
                }
            ]
        };

        var context = new RenderContext(
            showSensitive: false,
            showUnchangedValues: false,
            ignoreAzureIdCaseChanges: false,
            renderTarget: RenderTarget.GitHub,
            detailsDisplayMode: DetailsDisplayMode.Auto,
            valueFormatterRegistry: valueFormatterRegistry,
            iconProviderRegistry: iconProviderRegistry);

        renderer.Render(writer, change, context);
        var markdown = writer.Build();

        markdown.Should().Contain("- Storage Account 🆔\u00A0stapp in resource group 📁\u00A0rg-app of subscription 🔑\u00A000000000-0000-0000-0000-000000000000");
        markdown.Should().NotContain("`🆔\u00A0stapp`");
        markdown.Should().Contain($"+ {afterLongText}");
    }
}
