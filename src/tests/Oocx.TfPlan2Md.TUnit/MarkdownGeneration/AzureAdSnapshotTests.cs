using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureAD;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Snapshot tests covering Azure AD rendering scenarios.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
public class AzureAdSnapshotTests
{
    /// <summary>
    /// Parses Terraform plan JSON files for Azure AD snapshots.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies the Azure AD snapshot output matches the approved baseline.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureAd_Comprehensive_MatchesBaseline()
    {
        AssertAzureAdSnapshot("azuread-snapshot-plan.json", "azuread-snapshot.md");
    }

    /// <summary>
    /// Verifies the Azure AD group member snapshot output matches the approved baseline.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureAd_GroupMembers_MatchesBaseline()
    {
        AssertAzureAdSnapshot("azuread-group-members-plan.json", "azuread-group-members.md");
    }

    /// <summary>
    /// Verifies the Azure AD group members snapshot for known-after-apply IDs.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureAd_GroupMembersKnownAfterApply_MatchesBaseline()
    {
        AssertAzureAdSnapshot("azuread-group-members-known-after-apply-plan.json", "azuread-group-members-known-after-apply.md");
    }

    /// <summary>
    /// Verifies graceful degradation when the configuration block is missing.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureAd_GroupMembers_NoConfiguration_MatchesBaseline()
    {
        AssertAzureAdSnapshot("no-configuration-block-plan.json", "no-configuration-block.md");
    }

    /// <summary>
    /// Verifies the Feature 116 Azure AD app role assignment snapshot output matches the approved baseline
    /// and preserves key rendering invariants.
    /// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
    /// </summary>
    [Test]
    public void Snapshot_AzureAd_AppRoleAssignment_MatchesBaseline()
    {
        var markdown = RenderAzureAdPlan("azuread-app-role-assignment-plan.json");

        markdown.Should().Contain("<summary>➕ azuread_app_role_assignment <b><code>graph_user_read_all</code></b> — <code>👤 aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee</code> → <code>🛡️ User.Read.All</code> → <code>🎯 11111111-2222-3333-4444-555555555555</code></summary>");
        markdown.Should().Contain("azuread_app_role_assignment");
        markdown.Should().Contain("🛡️\u00A0User.Read.All`");
        markdown.Should().Contain("| User.Read.All | `df021288-bdef-4463-88db-98f22de89214` | built-in |");
        markdown.Should().Contain("99999999-9999-9999-9999-999999999999");
        markdown.Should().Contain("My Service Principal");
        markdown.Should().Contain("👤 My Service Principal");
        markdown.Should().Contain("🎯 Microsoft Graph");
        markdown.Should().Contain("→ <code>🛡️ 99999999-9999-9999-9999-999999999999</code> →");

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, "azuread-app-role-assignment.md");
        SnapshotTestAssertions.AssertMatchesSnapshot("azuread-app-role-assignment.md", markdown);
    }

    /// <summary>
    /// Renders a markdown report from an Azure AD plan test data file.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="testDataFile">The test data file name under TestData.</param>
    /// <returns>The rendered markdown output.</returns>
    private string RenderAzureAdPlan(string testDataFile)
    {
        var json = File.ReadAllText(Path.Combine("TestData", testDataFile));
        var plan = _parser.Parse(json);
        var principalMapper = PrincipalMapperFactory.Create(DemoPaths.AzureAdPrincipalMappingPath);
        var providerRegistry = CreateProviderRegistry(principalMapper);
        var valueFormatterRegistry = CreateValueFormatterRegistry(providerRegistry);
        var iconProviderRegistry = CreateIconProviderRegistry(providerRegistry);
        var model = new ReportModelBuilder(
            services: new ReportModelBuilderServices(
                PrincipalMapper: principalMapper,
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
    private void AssertAzureAdSnapshot(string testDataFile, string snapshotName)
    {
        var markdown = RenderAzureAdPlan(testDataFile);

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, snapshotName);
        SnapshotTestAssertions.AssertMatchesSnapshot(snapshotName, markdown);
    }

    /// <summary>
    /// Creates a provider registry that includes Azure AD support.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="principalMapper">The principal mapper used by the Azure AD module.</param>
    /// <returns>The configured provider registry.</returns>
    private static ProviderRegistry CreateProviderRegistry(IPrincipalMapper principalMapper)
    {
        var registry = IdentityTestServices.Enable(new ProviderRegistry());
        registry.RegisterProvider(new AzureADModule(
            principalMapper: principalMapper,
            appRoleResolver: MicrosoftGraphAppRoleResolver.CreateBuiltIn()));
        return registry;
    }

    /// <summary>
    /// Registers Azure AD value formatters for snapshot rendering.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="providerRegistry">The registry containing provider modules.</param>
    /// <returns>The configured value formatter registry.</returns>
    private static ValueFormatterRegistry CreateValueFormatterRegistry(ProviderRegistry providerRegistry)
    {
        return providerRegistry.CreateContributionSet().CreateValueFormatterRegistry();
    }

    /// <summary>
    /// Registers Azure AD icon providers for snapshot rendering.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="providerRegistry">The registry containing provider modules.</param>
    /// <returns>The configured icon provider registry.</returns>
    private static IconProviderRegistry CreateIconProviderRegistry(ProviderRegistry providerRegistry)
    {
        return providerRegistry.CreateContributionSet().CreateIconProviderRegistry();
    }
}
