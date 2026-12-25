using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Verifies in a real browser what the stylesheet does for replacements that keep the old object and for failed checks.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md.
/// </summary>
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlTerraform117BrowserTests
{
    /// <summary>The cards of the resources.</summary>
    private const string Cards = ".changes article.resource";

    /// <summary>Verifies that the filter for the new kind of change hides only its resources.</summary>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    public async Task ReplaceKeepFilter_HidesOnlyItsResources(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync("tf117/reasons-plan.json", scripts: false, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(15);

        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-replace-keep").UncheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, Cards + "[data-action=replace-keep]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, ".navigator li[data-action=replace-keep]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, Cards + "[data-action=replace]")).Should().Be(4);
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(13);
    }

    /// <summary>Verifies that the new kind of change has the colour of a replacement and its own border style.</summary>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    public async Task ReplaceKeepCard_LooksLikeAReplacementWithADashedEdge(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync("tf117/reasons-plan.json", scripts: false, cancellationToken: cancellationToken);
        const string Keep = "#r-terraform_data-keep_old";
        const string Replace = "#r-terraform_data-tainted";

        (await BrowserProbes.ComputedStyleAsync(report.Page, Keep, "border-left-color"))
            .Should().Be(await BrowserProbes.ComputedStyleAsync(report.Page, Replace, "border-left-color"));
        (await BrowserProbes.ComputedStyleAsync(report.Page, Keep, "border-left-style")).Should().Be("dashed");
        (await BrowserProbes.ComputedStyleAsync(report.Page, Replace, "border-left-style")).Should().Be("solid");
    }

    /// <summary>Verifies that the checks table stacks its cells on a phone and stays inside the page.</summary>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    public async Task ChecksTable_FitsANarrowScreen(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync("tf117/failed-conditions-plan.json", scripts: false, width: 360, cancellationToken: cancellationToken);

        (await BrowserProbes.ComputedStyleAsync(report.Page, ".checks tbody tr", "display")).Should().NotBe("table-row");
        (await report.Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(360);
    }
}
