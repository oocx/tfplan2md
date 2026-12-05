using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Snapshot tests covering Azure DevOps rendering scenarios.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
public class AzureDevOpsSnapshotTests
{
    /// <summary>
    /// Parses Terraform plan JSON files for Azure DevOps snapshots.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies the Azure DevOps snapshot output matches the approved baseline.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_Comprehensive_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot("azuredevops-snapshot-plan.json", "azuredevops-snapshot.md");
    }

    /// <summary>
    /// Verifies the Azure DevOps group member snapshot output matches the approved baseline.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_GroupMembers_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot(
            "azuredevops-group-members-plan.json",
            "azuredevops-group-members.md",
            mappingFile: "TestData/azdo-mapping.json");
    }

    /// <summary>
    /// Verifies that long mapped descriptors show only their short display value in the attribute table, while the
    /// <c>Large values</c> section keeps the display value together with the full descriptor.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2, UAT rework).
    /// </summary>
    [Test]
    public void RenderAzureDevOpsPlan_LongDescriptorsWithShortDisplayValues_ShowsDisplayValueInTableAndFullValueInLargeValues()
    {
        var markdown = RenderAzureDevOpsPlan(
            "azuredevops-long-principal-mapping-plan.json",
            "TestData/azdo-long-principal-mapping.json");

        var readers = ResourceBlock(markdown, "<code>readers</code>");
        readers.Should().Contain("| group | `👥\u00A0Readers` |", "the table shows only the short display value of the long group descriptor");
        readers.Should().Contain(
            "| members | `👤\u00A0Build Service`<br>`👤\u00A0Deploy Service Principal`<br>`👥\u00A0Security Auditors` |",
            "the table shows only the short display values of the long member descriptors");
        readers.Should().Contain("Large values: group (1 line, 1 change), members (3 lines, 3 changes)", "the full descriptors move to Large values");
        readers.Should().Contain("👥\u00A0Readers (vssgp.", "Large values keeps the display value and the descriptor");
        readers.Should().Contain("👤\u00A0Build Service (aad.", "Large values keeps the display value and the descriptor");

        var mixed = ResourceBlock(markdown, "<code>mixed_readers</code>");
        mixed.Should().Contain(
            "| members | `👤\u00A0Build Service`<br>`👤\u00A0Deploy Service Principal`<br>`👥\u00A0Security Auditors`<br>`(see Large values)` |",
            "an unmapped long entry in a partially mapped list points to Large values instead of repeating the descriptor");
        mixed.Should().Contain("Large values: group (1 line, 1 change), members (4 lines, 4 changes)", "the members list stays in Large values");
        mixed.Should().Contain(
            "\naad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC04ODg4ODg4ODg4\n",
            "the unmapped descriptor stays visible in full in Large values");

        var group = ResourceBlock(markdown, "<code>engineering</code>");
        group.Should().Contain("| descriptor | `👥\u00A0Engineering Leads` |", "the group's own descriptor follows the same rule");
        group.Should().Contain("Large values: descriptor (1 line, 1 change)", "the full descriptor moves to Large values");
        group.Should().Contain("| ➕ | `👥\u00A0Security Auditors (vssgp.", "dedicated member tables are not attribute tables and keep name and descriptor");
    }

    /// <summary>
    /// Returns the resource <c>&lt;details&gt;</c> block whose summary contains <paramref name="marker"/>.
    /// </summary>
    /// <param name="markdown">The rendered report.</param>
    /// <param name="marker">Text that identifies the resource summary.</param>
    /// <returns>The resource block.</returns>
    private static string ResourceBlock(string markdown, string marker)
    {
        const string blockStart = "<details style=";
        var summaryIndex = markdown.IndexOf(marker, System.StringComparison.Ordinal);
        summaryIndex.Should().BeGreaterThan(-1, $"the report contains a resource with {marker}");
        var start = markdown.LastIndexOf(blockStart, summaryIndex, System.StringComparison.Ordinal);
        var next = markdown.IndexOf(blockStart, summaryIndex, System.StringComparison.Ordinal);
        return next < 0 ? markdown[start..] : markdown[start..next];
    }

    /// <summary>
    /// Verifies the Azure DevOps long principal mapping snapshot matches the approved baseline.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/667.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_LongPrincipalMapping_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot(
            "azuredevops-long-principal-mapping-plan.json",
            "azuredevops-long-principal-mapping.md",
            mappingFile: "TestData/azdo-long-principal-mapping.json");
    }

    /// <summary>
    /// Verifies the Azure DevOps team member snapshot output matches the approved baseline.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_TeamMembers_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot("azuredevops-team-members-plan.json", "azuredevops-team-members.md");
    }

    /// <summary>
    /// Verifies the Azure DevOps user entitlement snapshot output matches the approved baseline.
    /// Related feature: docs/features/115-azuredevops-user-entitlement-summary/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_UserEntitlement_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot("azuredevops-user-entitlement-plan.json", "azuredevops-user-entitlement.md");
    }

    /// <summary>
    /// Verifies the Azure DevOps build definition snapshot output matches the approved baseline.
    /// This test covers the fix for the sensitive attribute bug where all variable attributes were
    /// incorrectly shown as "(sensitive)" when any variable had is_secret = true.
    /// Related issue: docs/issues/118-build-definition-variable-rendering/analysis.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureDevOps_BuildDefinitions_MatchesBaseline()
    {
        AssertAzureDevOpsSnapshot("azuredevops-build-definitions.json", "azuredevops-build-definitions.md");
    }

    /// <summary>
    /// Renders a markdown report from an Azure DevOps plan test data file.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="testDataFile">The test data file name under TestData.</param>
    /// <param name="mappingFile">Optional path to Azure mapping file for entity resolution.</param>
    /// <returns>The rendered markdown output.</returns>
    private string RenderAzureDevOpsPlan(string testDataFile, string? mappingFile = null)
    {
        var json = File.ReadAllText(Path.Combine("TestData", testDataFile));
        var plan = _parser.Parse(json);

        // Load mapping file if provided
        var mappingResult = AzureMappingFileLoader.Load(mappingFile, diagnosticContext: null);

        var providerRegistry = CreateProviderRegistry(mappingResult);
        var valueFormatterRegistry = CreateValueFormatterRegistry(providerRegistry);
        var iconProviderRegistry = CreateIconProviderRegistry(providerRegistry);
        var model = new ReportModelBuilder(
            services: new ReportModelBuilderServices(
                MetadataProvider: TestMetadataProvider.Instance,
                ProviderRegistry: providerRegistry,
                IconProviderRegistry: iconProviderRegistry)).Build(plan);
        var renderer = new MarkdownRenderer(
            providerRegistry: providerRegistry,
            valueFormatterRegistry: valueFormatterRegistry,
            iconProviderRegistry: iconProviderRegistry);

        return renderer.Render(model);
    }

    /// <summary>
    /// Asserts the rendered output matches the stored snapshot.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="testDataFile">The test data file name under TestData.</param>
    /// <param name="snapshotName">The snapshot file name under TestData/Snapshots.</param>
    /// <param name="mappingFile">Optional path to Azure mapping file for entity resolution.</param>
    private void AssertAzureDevOpsSnapshot(string testDataFile, string snapshotName, string? mappingFile = null)
    {
        var markdown = RenderAzureDevOpsPlan(testDataFile, mappingFile);

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, snapshotName);
        SnapshotTestAssertions.AssertMatchesSnapshot(snapshotName, markdown);
    }

    /// <summary>
    /// Creates a provider registry that includes Azure DevOps support.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="mappingResult">Optional mapping result for entity resolution.</param>
    /// <returns>The configured provider registry.</returns>
    private static ProviderRegistry CreateProviderRegistry(AzureMappingFileResult? mappingResult = null)
    {
        var registry = new ProviderRegistry();

        // Create mappers from mapping result if provided
        AzdoUserMapper? azdoUserMapper = null;
        AzdoGroupMapper? azdoGroupMapper = null;
        AzdoProjectMapper? azdoProjectMapper = null;

        if (mappingResult != null)
        {
            if (mappingResult.AzdoUsers.Count > 0)
            {
                azdoUserMapper = new AzdoUserMapper(mappingResult.AzdoUsers, diagnostics: null);
            }

            if (mappingResult.AzdoGroups.Count > 0)
            {
                azdoGroupMapper = new AzdoGroupMapper(mappingResult.AzdoGroups, diagnostics: null);
            }

            if (mappingResult.AzdoProjects.Count > 0)
            {
                azdoProjectMapper = new AzdoProjectMapper(mappingResult.AzdoProjects, diagnostics: null);
            }
        }

        registry.RegisterProvider(new AzureDevOpsModule(
            entityMapper: null,
            azdoUserMapper: azdoUserMapper,
            azdoGroupMapper: azdoGroupMapper,
            azdoProjectMapper: azdoProjectMapper));
        return registry;
    }

    /// <summary>
    /// Registers Azure DevOps value formatters for snapshot rendering.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="providerRegistry">The registry containing provider modules.</param>
    /// <returns>The configured value formatter registry.</returns>
    private static ValueFormatterRegistry CreateValueFormatterRegistry(ProviderRegistry providerRegistry)
    {
        return providerRegistry.CreateContributionSet().CreateValueFormatterRegistry();
    }

    /// <summary>
    /// Registers Azure DevOps icon providers for snapshot rendering.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="providerRegistry">The registry containing provider modules.</param>
    /// <returns>The configured icon provider registry.</returns>
    private static IconProviderRegistry CreateIconProviderRegistry(ProviderRegistry providerRegistry)
    {
        return providerRegistry.CreateContributionSet().CreateIconProviderRegistry();
    }
}
