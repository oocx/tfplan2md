using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the change map, resource previews and value explanations in Chromium: without scripts, by
/// keyboard, at the width of the PR Artifact, in both colour modes, with filters and in print.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 1, 4 and 10, All views).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlInsightBrowserTests
{
    /// <summary>How long a test waits for a popover: the interest delay is half a second.</summary>
    private const float PopoverWait = 5000;

    /// <summary>The squares that are not dimmed.</summary>
    private const string ActiveSquares = "() => [...document.querySelectorAll('.change-map a')].filter(a => getComputedStyle(a, '::before').opacity === '1').length";

    [Test]
    public async Task Square_NamesItsResource_AndOpensTheCard_ByKeyboard(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        var square = page.Locator(".change-map a[href='#r-module-data-azurerm_storage_account-media']");

        await square.FocusAsync();
        var name = await page.EvaluateAsync<string>("() => { const i = document.activeElement.querySelector('i'); return getComputedStyle(i, '::before').content + i.textContent; }");
        await page.Keyboard.PressAsync("Enter");

        name.Should().Contain("azurerm_storage_account").And.Contain("media");
        page.Url.Should().EndWith("#r-module-data-azurerm_storage_account-media");
        (await page.Locator("#r-module-data-azurerm_storage_account-media").IsVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task Highlight_DimsTheOtherSquares_WithoutScripts(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        (await page.EvaluateAsync<int>(ActiveSquares)).Should().Be(57);

        await page.Locator("#xm-risk").CheckAsync();
        (await page.EvaluateAsync<int>(ActiveSquares)).Should().Be(10);
        await page.Locator("#xm-findings").CheckAsync();
        (await page.EvaluateAsync<int>(ActiveSquares)).Should().Be(3);
        await page.Locator("#xm-all").CheckAsync();
        (await page.EvaluateAsync<int>(ActiveSquares)).Should().Be(57);
    }

    [Test]
    public async Task Filter_DimsTheSquaresOfHiddenCards_AndKeepsTheMapWhole(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.EvaluateAsync("() => { const box = document.querySelector('input[id^=fa-][id*=create]'); box.checked = !box.checked; }");

        var cards = await BrowserProbes.ShownCountAsync(page);
        cards.Should().BeInRange(1, 56);
        (await page.EvaluateAsync<int>(ActiveSquares)).Should().Be(cards);
        (await BrowserProbes.VisibleCountAsync(page, ".change-map a")).Should().Be(57, because: "a filter dims squares and does not move them");
    }

    [Test]
    public async Task Search_DimsTheSquaresWithoutAMatch(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.GetByRole(AriaRole.Searchbox).FillAsync("servicebus_queue");

        await page.WaitForFunctionAsync($"() => ({ActiveSquares})() === 5", null, new PageWaitForFunctionOptions { Timeout = PopoverWait });
        await page.GetByRole(AriaRole.Searchbox).FillAsync(string.Empty);
        await page.WaitForFunctionAsync($"() => ({ActiveSquares})() === 57", null, new PageWaitForFunctionOptions { Timeout = PopoverWait });
    }

    [Test]
    [Arguments("r-azurerm_role_assignment-kv", "td button[interestfor^=rp-]", "Role assignments in this plan")]
    [Arguments("r-module-app-azurerm_container_app_job-cleanup", "td button[interestfor^=ex-]", "Monday to Friday")]
    public async Task PreviewAndExplanation_OpenOnHoverAndFocus_WithoutScripts(string card, string invoker, string text, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, fragment: card, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator($"#{card} > details").EvaluateAsync("details => { details.open = true; }");
        var element = page.Locator($"#{card} {invoker}").Last;
        var popover = page.Locator("#" + await element.GetAttributeAsync("interestfor"));
        (await popover.IsVisibleAsync()).Should().BeFalse();

        await element.HoverAsync();
        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        (await popover.InnerTextAsync()).Should().Contain(text);
        await page.Mouse.MoveAsync(0, 0);
        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden, Timeout = PopoverWait });

        await element.FocusAsync();
        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        await page.Keyboard.PressAsync("Escape");
        (await popover.IsVisibleAsync()).Should().BeFalse(because: "Escape closes a popover");
    }

    [Test]
    [Arguments(1300, "r-module-network-azurerm_private_endpoint-jobs", "ins button[interestfor^=rp-]")]
    [Arguments(1300, "r-module-app-azurerm_service_plan-main", "ins button[interestfor^=ex-]")]
    [Arguments(ReportBrowser.PreviewWidth, "r-module-network-azurerm_private_endpoint-jobs", "ins button[interestfor^=rp-]")]
    [Arguments(ReportBrowser.PreviewWidth, "r-module-app-azurerm_service_plan-main", "ins button[interestfor^=ex-]")]
    public async Task Popover_AtTheRightEdge_StaysWideEnoughToRead(int width, string card, string invoker, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, width: width, fragment: card, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator($"#{card} > details").EvaluateAsync("details => { details.open = true; }");
        var element = page.Locator($"#{card} {invoker}").First;

        await element.ClickAsync();

        var box = await page.Locator("#" + await element.GetAttributeAsync("interestfor")).BoundingBoxAsync();
        box!.Width.Should().BeGreaterThanOrEqualTo(220);
        box.X.Should().BeGreaterThanOrEqualTo(0);
        (box.X + box.Width).Should().BeLessThanOrEqualTo(width);
    }

    [Test]
    public async Task Preview_LinksToTheCard(CancellationToken cancellationToken)
    {
        const string Card = "r-azurerm_role_assignment-kv";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, fragment: Card, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator($"#{Card} > details").EvaluateAsync("details => { details.open = true; }");
        var element = page.Locator($"#{Card} td button[interestfor^=rp-]").Last;
        var popover = page.Locator("#" + await element.GetAttributeAsync("interestfor"));

        await element.ClickAsync();
        await popover.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Open resource" }).ClickAsync();

        page.Url.Should().EndWith("#r-azurerm_user_assigned_identity-api");
    }

    [Test]
    [Arguments(ColorScheme.Light)]
    [Arguments(ColorScheme.Dark)]
    public async Task PreviewWidth_FitsTheWindow_WithReadableContrast(ColorScheme colors, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, width: ReportBrowser.PreviewWidth, colors: colors, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('article details').forEach(details => { details.open = true; })");

        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(ReportBrowser.PreviewWidth);
        foreach (var action in new[] { "delete", "replace", "update", "create" })
        {
            (await BrowserProbes.ContrastAsync(page, $".change-map [data-action={action}] a", "::before")).Should().BeGreaterThanOrEqualTo(4.5, because: action + " must be readable");
        }

        // Every popover fits, and its text is readable on its own background.
        var problems = await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('.value-popover[id^=rp-], [popover][id^=ex-]')].flatMap(popover => {
              popover.showPopover();
              const box = popover.getBoundingClientRect();
              const wide = popover.scrollWidth > popover.clientWidth + 1 || box.width > innerWidth;
              popover.hidePopover();
              return wide ? [popover.id] : [];
            })
            """);
        problems.Should().BeEmpty();
        (await BrowserProbes.ContrastAsync(page, "[popover][id^=ex-] p")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, ".preview th")).Should().BeGreaterThanOrEqualTo(4.5);
    }

    [Test]
    public async Task Print_ShowsTheMap_AndThePreviewContentTheOldPopoversPrinted(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Insights, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });

        (await BrowserProbes.VisibleCountAsync(page, ".change-map a")).Should().Be(57);
        (await BrowserProbes.VisibleCountAsync(page, "[popover][id^=ex-]")).Should().Be(0, because: "an explanation is not part of the plan");
        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth > innerWidth + 1 ? 1 : 0")).Should().Be(0);
    }
}
