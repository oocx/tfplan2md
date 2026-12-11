using System.IO;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Snapshot tests for the ABAC condition section of role assignments on every render target.
/// The conditions plan and its principal mapping are the UAT plan of the feature, linked into TestData.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7, Snapshots).
/// </summary>
public class RoleAssignmentConditionSnapshotTests
{
    /// <summary>The plan with every condition scenario of the UAT plan.</summary>
    internal const string ConditionsPlan = "TestData/role-assignment-conditions-plan.json";

    /// <summary>The principal mapping that names the service principal, the groups and the custom role.</summary>
    internal const string ConditionsPrincipals = "TestData/role-assignment-conditions-principals.json";

    /// <summary>
    /// Verifies the #695 plan renders the delegation section on the default target.
    /// </summary>
    [Test]
    public void Snapshot_Issue695_MatchesBaseline()
        => AssertSnapshot(Render("TestData/issue-695-condition-plan.json", principalsPath: null, RenderTarget.AzureDevOps), "role-assignment-condition-issue-695.md", RenderTarget.AzureDevOps);

    /// <summary>
    /// Verifies heredoc ABAC condition rendering alongside large (>100-char) description and extra attributes.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Snapshot_RoleAssignmentConditionAndLargeDescription_MatchesBaseline()
        => AssertSnapshot(Render("TestData/role-assignment-condition-large-attrs-plan.json", principalsPath: null, RenderTarget.AzureDevOps), "role-assignment-condition-large-attrs.md", RenderTarget.AzureDevOps);

    /// <summary>
    /// Verifies the conditions plan on Azure DevOps.
    /// </summary>
    [Test]
    public void Snapshot_RoleAssignmentConditions_AzureDevOps_MatchesBaseline()
        => AssertSnapshot(RenderConditionsPlan(RenderTarget.AzureDevOps), "role-assignment-conditions.md", RenderTarget.AzureDevOps);

    /// <summary>
    /// Verifies the conditions plan on GitHub.
    /// </summary>
    [Test]
    public void Snapshot_RoleAssignmentConditions_GitHub_MatchesBaseline()
        => AssertSnapshot(RenderConditionsPlan(RenderTarget.GitHub), "role-assignment-conditions-github.md", RenderTarget.GitHub);

    /// <summary>
    /// Verifies the conditions plan on Bitbucket, including its post-processing.
    /// </summary>
    [Test]
    public void Snapshot_RoleAssignmentConditions_Bitbucket_MatchesBaseline()
        => AssertSnapshot(RenderConditionsPlan(RenderTarget.Bitbucket), "role-assignment-conditions-bitbucket.md", RenderTarget.Bitbucket);

    /// <summary>
    /// Verifies that a mapped random GUID compared with no known attribute resolves by default, while an unmapped one
    /// stays "not resolved" (feature 147, ABAC conditions).
    /// </summary>
    [Test]
    public void Snapshot_OtherGuidsResolved_MatchesBaseline()
        => AssertSnapshot(
            Render("TestData/role-assignment-condition-other-guids-plan.json", "TestData/role-assignment-condition-other-guids-principals.json", RenderTarget.AzureDevOps),
            "role-assignment-condition-other-guids.md",
            RenderTarget.AzureDevOps);

    /// <summary>
    /// Renders the conditions plan with its principal mapping, as the CLI does for one target.
    /// </summary>
    /// <param name="target">The render target.</param>
    /// <returns>The markdown, post-processed for Bitbucket.</returns>
    internal static string RenderConditionsPlan(RenderTarget target)
        => Render(ConditionsPlan, ConditionsPrincipals, target);

    /// <summary>
    /// Renders a plan with the AzureRM and AzApi providers and an optional principal mapping.
    /// </summary>
    /// <param name="planPath">The plan path.</param>
    /// <param name="principalsPath">The mapping file path, or <c>null</c> for none.</param>
    /// <param name="target">The render target.</param>
    /// <returns>The markdown, post-processed for Bitbucket.</returns>
    private static string Render(string planPath, string? principalsPath, RenderTarget target)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(planPath));
        var registry = CreateProviderRegistry(principalsPath, target, out var principalMapper);
        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: target),
            new ReportModelBuilderServices(PrincipalMapper: principalMapper, MetadataProvider: TestMetadataProvider.Instance, ProviderRegistry: registry))
            .Build(plan);
        var markdown = new MarkdownRenderer(providerRegistry: registry).Render(model);
        return target == RenderTarget.Bitbucket ? BitbucketMarkdownPostProcessor.Process(markdown) : markdown;
    }

    /// <summary>
    /// Creates the AzureRM and AzApi providers with the mapping-based resolvers the CLI uses.
    /// </summary>
    /// <param name="principalsPath">The mapping file path, or <c>null</c> for none.</param>
    /// <param name="target">The render target, which selects the large value format.</param>
    /// <param name="principalMapper">The principal mapper, for the report model builder.</param>
    /// <returns>The provider registry.</returns>
    private static ProviderRegistry CreateProviderRegistry(string? principalsPath, RenderTarget target, out IPrincipalMapper principalMapper)
    {
        var mapping = principalsPath is null ? null : AzureMappingFileLoader.Load(principalsPath, diagnosticContext: null);
        principalMapper = mapping is null
            ? new NullPrincipalMapper()
            : new PrincipalMapper(mapping.Principals, mapping.PrincipalTypes, diagnosticContext: null);
        var entityMapper = mapping is null
            ? new AzureEntityMapper([], [], [], diagnosticContext: null)
            : new AzureEntityMapper(mapping.Subscriptions, mapping.ManagementGroups, mapping.Tenants, diagnosticContext: null);
        var scopeFormatter = new EnrichedAzureScopeFormatter(entityMapper);
        var roleResolver = new AzureRoleDefinitionResolver(mapping?.Roles ?? []);
        var largeValueFormat = target == RenderTarget.AzureDevOps ? LargeValueFormat.InlineDiff : LargeValueFormat.SimpleDiff;

        var registry = IdentityTestServices.Enable(new ProviderRegistry(), mapping, scopeFormatter);
        registry.RegisterProvider(new AzureRMModule(largeValueFormat, principalMapper, scopeFormatter, entityMapper, roleResolver));
        registry.RegisterProvider(new AzApiModule(scopeFormatter, entityMapper, principalMapper, roleResolver));
        return registry;
    }

    /// <summary>
    /// Checks the emoji spacing rule (except on Bitbucket, whose post-processing writes plain spaces) and the baseline.
    /// </summary>
    /// <param name="markdown">The markdown.</param>
    /// <param name="snapshotName">The snapshot file name.</param>
    /// <param name="target">The render target.</param>
    private static void AssertSnapshot(string markdown, string snapshotName, RenderTarget target)
    {
        if (target != RenderTarget.Bitbucket)
        {
            SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, snapshotName);
        }

        SnapshotTestAssertions.AssertMatchesSnapshot(snapshotName, markdown);
    }
}
