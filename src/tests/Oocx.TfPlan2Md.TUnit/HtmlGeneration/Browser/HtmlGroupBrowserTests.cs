using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the groups of equal changes and the drawing of replacement causes in Chromium: the filter, links to
/// filtered cards, both layouts of the drawing, and the width of the PR Artifact in both colour modes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 2 and 3, All views).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlGroupBrowserTests
{
    /// <summary>The number of resources of the plan.</summary>
    private const int Total = 64;

    /// <summary>The resources that change in the same way as others.</summary>
    private const int Equal = 43;

    /// <summary>The visible cards.</summary>
    private const string Cards = "article.resource";

    /// <summary>One of the equal resources.</summary>
    private const string EqualCard = "r-module-logs-azurerm_storage_account-main-0-";

    [Test]
    [Arguments(true, Total)]
    [Arguments(false, Total - Equal + 1)]
    public async Task Filter_HidesTheEqualCards_AndALinkFromTheGroupStillWorks(bool scripts, int shownAfterLink, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Groups, scripts, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.EvaluateAsync("() => { document.getElementById('fs').checked = true; }");
        (await BrowserProbes.VisibleCountAsync(page, Cards)).Should().Be(Total - Equal);
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(Total - Equal);

        await page.Locator("#sc-0 > details > div > details > summary").ClickAsync();
        await page.Locator($"#sc-0 a[href='#{EqualCard}']").ClickAsync();

        (await page.Locator("#" + EqualCard).IsVisibleAsync()).Should().BeTrue();
        (await BrowserProbes.VisibleCountAsync(page, Cards)).Should().Be(shownAfterLink, because: "the script resets the filters, as for every link to a hidden card; the stylesheet shows only this card");
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(shownAfterLink, because: "the count follows the cards");
    }

    [Test]
    public async Task CardAndDrawing_LinkToEachOther_ByKeyboard(CancellationToken cancellationToken)
    {
        const string Card = "r-module-app-azurerm_private_endpoint-sql";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Groups, scripts: false, fragment: Card, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.Locator($"#{Card} .note a").First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var node = page.Locator(".node:target");
        (await node.InnerTextAsync()).Should().Contain("azurerm_private_endpoint").And.Contain("sql");

        await node.Locator("a").First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        page.Url.Should().EndWith("#" + Card);
    }

    /// <summary>
    /// From 1,280 px on, the navigator takes a part of the window, so the drawing has less room than in the PR Artifact.
    /// </summary>
    /// <param name="width">The width of the window.</param>
    /// <param name="isHorizontal">Whether the drawing runs from left to right.</param>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    [Arguments(1700, true)]
    [Arguments(ReportBrowser.PreviewWidth, true)]
    [Arguments(1280, false)]
    public async Task Drawing_RunsFromLeftToRight_OnlyWithEnoughRoom(int width, bool isHorizontal, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Groups, scripts: false, width: width, cancellationToken: cancellationToken);
        var page = report.Page;
        var chain = page.Locator(".chain").Filter(new LocatorFilterOptions { HasText = "azurerm_private_dns_a_record" });

        var start = await chain.Locator(".node").First.BoundingBoxAsync();
        var last = await chain.Locator(".node").Filter(new LocatorFilterOptions { HasText = "azurerm_private_dns_a_record" }).BoundingBoxAsync();

        (last!.X > start!.X + start.Width).Should().Be(isHorizontal);
        (last.X + last.Width).Should().BeLessThanOrEqualTo(width);
        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(width);
    }

    [Test]
    [Arguments(ColorScheme.Light)]
    [Arguments(ColorScheme.Dark)]
    public async Task PreviewWidth_FitsTheWindow_WithReadableContrast(ColorScheme colors, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Groups, scripts: false, width: ReportBrowser.PreviewWidth, colors: colors, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('main details').forEach(details => { details.open = true; })");

        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(ReportBrowser.PreviewWidth);
        foreach (var selector in new[] { ".node small", ".node code", ".node p", ".same-changes summary > span", ".same-changes td code", ".same-changes li a" })
        {
            (await BrowserProbes.ContrastAsync(page, selector)).Should().BeGreaterThanOrEqualTo(4.5, because: selector + " must be readable");
        }
    }

    /// <summary>
    /// Opens every preview with its link in the middle of the screen, where neither side has room for a long one. The page
    /// runs scripts, because the check waits for a new frame after each step.
    /// </summary>
    [Test]
    [Arguments(ReportBrowser.Insights, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.Insights, 1300)]
    [Arguments(ReportBrowser.Groups, ReportBrowser.PreviewWidth)]
    public async Task Preview_StaysOnTheScreen(string name, int width, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(name, scripts: true, width: width, cancellationToken: cancellationToken);

        var problems = await report.Page.EvaluateAsync<string[]>(
            """
            async () => {
              document.querySelectorAll('article details').forEach(details => { details.open = true; });
              const problems = [];
              let checkedCount = 0;
              for (const popover of document.querySelectorAll('.preview[popover]')) {
                const invoker = [...document.querySelectorAll(`main [interestfor="${popover.id}"]`)].find(element => element.checkVisibility());
                if (!invoker) { continue; }
                invoker.scrollIntoView({ block: 'center', behavior: 'instant' });
                popover.showPopover({ source: invoker });
                await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                const box = popover.getBoundingClientRect();
                if (box.height === 0 || box.top < 0 || box.left < 0 || box.right > innerWidth || box.bottom > innerHeight) {
                  problems.push(`${popover.id}: ${Math.round(box.top)} to ${Math.round(box.bottom)}`);
                }
                popover.hidePopover();
                checkedCount++;
              }
              return checkedCount === 0 ? ['no preview checked'] : problems;
            }
            """);

        problems.Should().BeEmpty();
    }

    /// <summary>
    /// A long value does not squeeze the column of the attribute names until a short name such as "name" breaks.
    /// </summary>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    public async Task Preview_KeepsShortAttributeNamesOnOneLine(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Groups, scripts: true, width: ReportBrowser.PreviewWidth, cancellationToken: cancellationToken);

        var lines = await report.Page.EvaluateAsync<int[]>(
            """
            () => {
              const lines = [];
              for (const popover of document.querySelectorAll('.preview[popover]')) {
                popover.showPopover();
                for (const name of popover.querySelectorAll('th')) {
                  if (name.textContent.length > 8) { continue; }
                  const range = document.createRange();
                  range.selectNodeContents(name);
                  lines.push(new Set([...range.getClientRects()].map(box => Math.round(box.top))).size);
                }
                popover.hidePopover();
              }
              return lines;
            }
            """);

        lines.Should().NotBeEmpty().And.OnlyContain(count => count == 1);
    }
}
