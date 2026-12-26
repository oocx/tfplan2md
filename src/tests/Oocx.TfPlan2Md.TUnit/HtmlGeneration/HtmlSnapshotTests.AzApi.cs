using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Snapshot tests for the AzAPI provider views of the HTML report (§3.7 step 4).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
public partial class HtmlSnapshotTests
{
    /// <summary>
    /// Covers <c>azapi_resource</c> and <c>azapi_update_resource</c> on create, update, replace and delete: the facts with
    /// the documentation link, a changed API version, grouped body rows, list tables, a JSON text body, a large value, a
    /// condition, a changed <c>sensitive_body_version</c> and output values.
    /// </summary>
    [Test]
    public void AzApiResources_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "Html", "azapi-views-plan.json"), mappingPath: null);

        html.Should().Contain("aria-label=\"Body of azapi_resource.web\"", because: "the body has its own section")
            .And.Contain("aria-label=\"siteConfig.appSettings of azapi_resource.web\"", because: "a list of simple objects is a table")
            .And.Contain("aria-label=\"subnets of azapi_resource.vnet\"", because: "so is a list in a JSON text body")
            .And.Contain("aria-label=\"Output values of azapi_resource.web\"", because: "output values have their own section")
            .And.Contain("<section class=\"condition\"", because: "the condition has its own section");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azapi-resources.html", html);
    }

    /// <summary>
    /// Covers <c>azapi_output_values</c> with values marked sensitive, beside the other masked azapi values.
    /// </summary>
    [Test]
    public void AzApiMaskedValues_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "Html", "azapi-view-secrets-plan.json"), mappingPath: null);

        html.Should().Contain("aria-label=\"Output values of azapi_output_values.values\"", because: "output values have their own section");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azapi-masked-values.html", html);
    }

    /// <summary>
    /// The states without rows say so.
    /// </summary>
    [Test]
    public void AzApiPlans_ExplainEmptyBodies()
    {
        Render(Path.Combine("TestData", "azapi-empty-body-plan.json"), mappingPath: null).Should().Contain("<strong>Body</strong> — empty");
        Render(Path.Combine("TestData", "azapi-output-update-unchanged-plan.json"), mappingPath: null).Should().Contain("<strong>Output values</strong> — no changes");
    }
}
