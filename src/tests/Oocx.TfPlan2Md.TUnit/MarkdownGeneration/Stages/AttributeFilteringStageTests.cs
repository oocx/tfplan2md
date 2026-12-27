using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.MarkdownGeneration.Stages;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Stages;

/// <summary>
/// Tests for the explicit attribute-filtering stage.
/// Related feature: docs/features/110-refactoring-opportunities/specification.md.
/// </summary>
public class AttributeFilteringStageTests
{
    private const string DisplayNameAttribute = "display_name";
    private const string ScopeBefore = "/subscriptions/ABC123/resourceGroups/my-rg";
    private const string ScopeAfter = "/subscriptions/abc123/resourceGroups/my-rg";

    /// <summary>
    /// Verifies Azure ID case-only attribute rows are removed by the extracted stage.
    /// </summary>
    [Test]
    public void AttributeFilteringStage_Build_SuppressesCaseChangeOnlyAttributes()
    {
        var filterRegistry = new AttributeChangeFilterRegistry();
        new AzureRMModule(LargeValueFormat.InlineDiff, new NullPrincipalMapper())
            .RegisterAttributeChangeFilters(filterRegistry);
        var stage = new AttributeFilteringStage(
            ignoreAzureIdCaseChanges: true,
            attributeChangeFilterRegistry: filterRegistry,
            summaryBuilder: new ResourceSummaryBuilder());
        var resourceChange = new ResourceChangeModel
        {
            Address = "azurerm_role_assignment.example",
            ModuleAddress = string.Empty,
            Type = "azurerm_role_assignment",
            Name = "example",
            ProviderName = "azurerm",
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new AttributeChangeModel
                {
                    Name = "scope",
                    Before = ScopeBefore,
                    After = ScopeAfter
                },
                new AttributeChangeModel
                {
                    Name = DisplayNameAttribute,
                    Before = "old-name",
                    After = "new-name"
                }
            }
        };
        resourceChange.ChangedAttributesSummary = ResourceSummaryHtmlBuilder.BuildChangedAttributesSummary(resourceChange);

        var filtered = stage.Build([resourceChange]);

        filtered.Should().ContainSingle();
        filtered[0].AttributeChanges.Should().HaveCount(1);
        filtered[0].AttributeChanges.Single().Name.Should().Be(DisplayNameAttribute);
        filtered[0].AllChangesSuppressedByFilter.Should().BeFalse();
        filtered[0].ChangedAttributesSummary.Should().Contain(DisplayNameAttribute);
        filtered[0].ChangedAttributesSummary.Should().NotContain("scope");
    }

    /// <summary>
    /// Verifies <see cref="ResourceChangeModel.AllChangesSuppressedByFilter"/> becomes true when every changed row
    /// was suppressed even when unchanged rows remain (Issue 169 F4).
    /// </summary>
    [Test]
    public void AttributeFilteringStage_Build_AllChangedSuppressedWithUnchangedRowRemaining_SetsAllChangesSuppressedByFilterTrue()
    {
        var filterRegistry = new AttributeChangeFilterRegistry();
        new AzureRMModule(LargeValueFormat.InlineDiff, new NullPrincipalMapper())
            .RegisterAttributeChangeFilters(filterRegistry);
        var stage = new AttributeFilteringStage(
            ignoreAzureIdCaseChanges: true,
            attributeChangeFilterRegistry: filterRegistry,
            summaryBuilder: new ResourceSummaryBuilder());
        var resourceChange = new ResourceChangeModel
        {
            Address = "azurerm_role_assignment.example",
            ModuleAddress = string.Empty,
            Type = "azurerm_role_assignment",
            Name = "example",
            ProviderName = "azurerm",
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new AttributeChangeModel
                {
                    Name = "scope",
                    Before = ScopeBefore,
                    After = ScopeAfter,
                    IsUnchanged = false
                },
                new AttributeChangeModel
                {
                    Name = "name",
                    Before = "stable",
                    After = "stable",
                    IsUnchanged = true
                }
            }
        };

        var filtered = stage.Build([resourceChange]);

        filtered.Should().ContainSingle();
        filtered[0].AttributeChanges.Should().ContainSingle(a => a.Name == "name");
        filtered[0].AllChangesSuppressedByFilter.Should().BeTrue();
    }

    /// <summary>
    /// Verifies unchanged Azure ID rows retained for <c>--show-unchanged-values</c> are never suppressed as case-only diffs.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void AttributeFilteringStage_Build_RetainsExactMatchUnchangedAzureId()
    {
        const string identicalScope = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-hub/providers/Microsoft.Network/firewallPolicies/fwpol-hub";
        var filterRegistry = new AttributeChangeFilterRegistry();
        new AzureRMModule(LargeValueFormat.InlineDiff, new NullPrincipalMapper())
            .RegisterAttributeChangeFilters(filterRegistry);
        var stage = new AttributeFilteringStage(
            ignoreAzureIdCaseChanges: true,
            attributeChangeFilterRegistry: filterRegistry,
            summaryBuilder: new ResourceSummaryBuilder());
        var resourceChange = new ResourceChangeModel
        {
            Address = "azurerm_firewall_policy_rule_collection_group.a_to_b",
            ModuleAddress = string.Empty,
            Type = "azurerm_firewall_policy_rule_collection_group",
            Name = "a_to_b",
            ProviderName = "registry.terraform.io/hashicorp/azurerm",
            Action = "update",
            ActionSymbol = ActionIcons.Update,
            AttributeChanges = new List<AttributeChangeModel>
            {
                new AttributeChangeModel
                {
                    Name = "firewall_policy_id",
                    Before = identicalScope,
                    After = identicalScope,
                    IsUnchanged = true
                }
            }
        };

        var filtered = stage.Build([resourceChange]);

        filtered.Should().ContainSingle();
        filtered[0].AttributeChanges.Should().ContainSingle(a => a.Name == "firewall_policy_id");
    }
}
