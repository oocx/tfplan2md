using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the names for networks and addresses, in Chromium.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlNetworkNameBrowserTests
{
    /// <summary>
    /// Returns by how many pixels each table and the page are wider than their place, with all cards open.
    /// </summary>
    private const string Overflows =
        """
        async () => {
          document.querySelectorAll('details').forEach(element => element.open = true);
          await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
          const wide = element => element.scrollWidth - element.clientWidth;
          return [wide(document.documentElement), ...Array.from(document.querySelectorAll('.changes table'), table => wide(table.parentElement))];
        }
        """;

    /// <summary>
    /// The search finds the resources that show the name of an address.
    /// </summary>
    /// <param name="text">The text to search for.</param>
    /// <param name="expected">A resource that shows the name only next to an address.</param>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    [Arguments("office-berlin", "azurerm_network_security_group.web")]
    [Arguments("vm-build", "azurerm_firewall_network_rule_collection.shop")]
    [Arguments("DATACENTER-frank", "azurerm_route_table.shop")]
    public async Task Search_NameOfAddress_FindsResource(string text, string expected, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.NetworkNames, scripts: true, cancellationToken: cancellationToken);

        await report.Page.Locator("#search").FillAsync(text);

        var visible = await report.Page.EvaluateAsync<string[]>(
            "() => Array.from(document.querySelectorAll('.changes article.resource')).filter(e => e.checkVisibility()).map(e => e.dataset.address)");
        visible.Should().Contain(expected).And.NotContain("azurerm_subnet.data");
    }

    /// <summary>
    /// Names wrap below their address and make neither a table nor the page wider.
    /// </summary>
    /// <param name="width">The width of the window.</param>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    [Arguments(ReportBrowser.PreviewWidth)]
    [Arguments(1280)]
    public async Task Names_MakeNoTableWider(int width, CancellationToken cancellationToken)
    {
        await using var with = await ReportBrowser.OpenAsync(ReportBrowser.NetworkNames, scripts: true, width: width, cancellationToken: cancellationToken);
        await using var without = await ReportBrowser.OpenAsync(ReportBrowser.NetworkNamesOff, scripts: true, width: width, cancellationToken: cancellationToken);

        var overflows = await with.Page.EvaluateAsync<int[]>(Overflows);

        overflows.Should().HaveCountGreaterThan(5).And.Equal(await without.Page.EvaluateAsync<int[]>(Overflows));
    }

    /// <summary>
    /// A popover with a resource ID is a named group, because it has a copy button. One with text only is a tooltip.
    /// </summary>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    public async Task Popover_WithCopyButton_IsNamedGroup(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.NetworkNames, scripts: true, cancellationToken: cancellationToken);
        var popovers = report.Page.Locator(".net-popover");
        var withButton = report.Page.Locator(".net-popover:has(button)");

        (await withButton.CountAsync()).Should().BePositive().And.BeLessThan(await popovers.CountAsync());
        (await report.Page.Locator(".net-popover[role=group][popover=auto][aria-label^='About '], .net-popover[role=group][popover=''][aria-label^='About ']").CountAsync()).Should().Be(await withButton.CountAsync());
        (await report.Page.Locator(".net-popover[role=tooltip][popover=hint]:not(:has(button))").CountAsync()).Should().Be(await popovers.CountAsync() - await withButton.CountAsync());

        var card = report.Page.Locator("[data-address='azurerm_network_security_group.web']");
        await card.EvaluateAsync("element => element.querySelectorAll('details').forEach(details => details.open = true)");
        await card.Locator("button[interestfor]", new LocatorLocatorOptions { HasText = "10.10.5.20/32" }).First.ClickAsync();
        (await report.Page.GetByRole(AriaRole.Group, new PageGetByRoleOptions { Name = "About 10.10.5.20/32" }).GetByRole(AriaRole.Button).IsVisibleAsync()).Should().BeTrue();
    }
}
