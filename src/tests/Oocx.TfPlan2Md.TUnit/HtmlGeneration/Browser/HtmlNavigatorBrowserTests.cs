using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the navigator beside the report, in Chromium with scripts disabled.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlNavigatorBrowserTests
{
    [Test]
    [Arguments("r-azurerm_storage_account-legacy")]
    [Arguments("r-azapi_resource-container_app")]
    [Arguments("r-module-network-azurerm_subnet-db")]
    [Arguments("r-module-network-azurerm_network_security_group-app")]
    [Arguments("r-module-security-azurerm_key_vault-main")]
    public async Task ClickedEntry_IsTheHighlightedOne_AndItsCardIsBelowTheToolbar(string id, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.Locator($".navigator a[href='#{id}']").ClickAsync();

        await Microsoft.Playwright.Assertions.Expect(page.Locator(".navigator a:target-current")).ToHaveAttributeAsync("href", "#" + id);
        var toolbar = await page.Locator(".toolbar").BoundingBoxAsync();
        var card = await page.Locator("#" + id).BoundingBoxAsync();
        (card!.Y - (toolbar!.Y + toolbar.Height)).Should().BeInRange(0, 40, because: "the card starts right below the sticky toolbar");
    }

    [Test]
    public async Task ModuleHeader_StaysInView_AndItsBarShowsTheMix(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;

        var tops = await page.EvaluateAsync<double[]>(
            "() => { const nav = document.querySelector('.navigator'); nav.scrollTop = 300; return [nav, nav.querySelector('summary')].map(e => e.getBoundingClientRect().top); }");
        var parts = await page.EvaluateAsync<double[]>(
            "() => ['delete', 'create'].map(action => document.querySelector(`.navigator .mix > [data-action=${action}]`).getBoundingClientRect().width)");

        tops[1].Should().BeApproximately(tops[0], 1);
        parts[0].Should().BeGreaterThan(2);
        parts[1].Should().BeGreaterThan(parts[0] * 5, because: "the root module destroys 1 resource and adds 13");
        (await page.EvaluateAsync<bool>("() => { const nav = document.querySelector('.navigator'); return nav.scrollWidth <= nav.clientWidth; }")).Should().BeTrue();
    }

    [Test]
    [Arguments("xt-light")]
    [Arguments("xt-dark")]
    public async Task SymbolsAndMarks_HaveEnoughContrast(string theme, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#" + theme).CheckAsync();

        foreach (var action in new[] { "create", "update", "replace", "delete" })
        {
            (await BrowserProbes.ContrastAsync(page, $".navigator .counts > [data-action={action}]")).Should().BeGreaterThanOrEqualTo(4.5, because: action);
        }

        foreach (var severity in new[] { "high", "low" })
        {
            (await BrowserProbes.ContrastAsync(page, $".navigator b[data-severity={severity}]")).Should().BeGreaterThanOrEqualTo(4.5, because: severity);
        }

        (await BrowserProbes.ContrastAsync(page, ".navigator li small")).Should().BeGreaterThanOrEqualTo(4.5);
    }
}
