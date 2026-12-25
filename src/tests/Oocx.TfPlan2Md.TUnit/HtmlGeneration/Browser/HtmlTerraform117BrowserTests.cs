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

    /// <summary>Verifies that the link of a failed check leads to its resource, also when a filter or the search hides it.</summary>
    /// <param name="hiddenBy">What hides the resource.</param>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    [Arguments("nothing")]
    [Arguments("filter")]
    [Arguments("search")]
    public async Task CheckLink_ShowsItsResource(string hiddenBy, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync("tf117/failed-conditions-plan.json", scripts: true, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;
        var link = page.Locator(".checks a").First;
        var id = (await link.GetAttributeAsync("href"))!;
        if (hiddenBy == "filter")
        {
            var action = await page.Locator(id).GetAttributeAsync("data-action");
            await page.Locator("button[popovertarget=filters]").ClickAsync();
            await page.Locator("#fa-" + action).UncheckAsync();
            await page.Keyboard.PressAsync("Escape");
        }
        else if (hiddenBy == "search")
        {
            await page.Locator("#search").FillAsync("no such resource");
        }

        // Not IsVisibleAsync: it reads the computed style of the hidden heading, and Chromium then keeps that style.
        var heading = id + " > details > summary";
        (await BrowserProbes.VisibleCountAsync(page, heading)).Should().Be(hiddenBy == "nothing" ? 1 : 0);
        await link.ClickAsync();

        (await BrowserProbes.VisibleCountAsync(page, heading)).Should().Be(1);
        (await page.Locator(id + " > details").GetAttributeAsync("open")).Should().NotBeNull();
        (await page.Locator("#search").InputValueAsync()).Should().BeEmpty();
        report.ScriptErrors.Should().BeEmpty();
    }
}
