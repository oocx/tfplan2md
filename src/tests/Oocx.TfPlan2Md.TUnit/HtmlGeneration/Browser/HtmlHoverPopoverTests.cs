using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the hover popovers, in Chromium with scripts disabled: identities, findings on attributes, large
/// value previews and port explanations open on hover and on keyboard focus (<c>interestfor</c>), and each has an
/// accessible name.
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlHoverPopoverTests
{
    /// <summary>How long a test waits for a popover: the interest delay is half a second.</summary>
    private const float PopoverWait = 7500;

    /// <summary>
    /// Opens the popovers with the most text of each kind, with their buttons at the top, in the middle and at the end of the
    /// window. Returns the ones that a reader cannot read. The page runs scripts, because the check waits for new frames.
    /// </summary>
    private const string UnreadablePopovers =
        """
        async () => {
          const drawn = () => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
          document.querySelectorAll('details').forEach(details => { details.open = true; });
          const popoverOf = button => document.getElementById(button.getAttribute('interestfor') ?? button.getAttribute('popovertarget'));
          const buttons = [...document.querySelectorAll('main :is([popovertarget], [interestfor])')].filter(button => button.checkVisibility() && popoverOf(button)?.matches('.value-popover'));
          const errors = buttons.length === 0 ? ['no popover checked'] : [];
          for (const [kind, alike] of Object.entries(Object.groupBy(buttons, button => popoverOf(button).id.split('-')[0]))) {
            for (const button of alike.sort((a, b) => popoverOf(b).textContent.length - popoverOf(a).textContent.length).slice(0, 5)) {
              const popover = popoverOf(button);
              for (const block of ['start', 'center', 'end']) {
                button.scrollIntoView({ block });
                await drawn();
                popover.showPopover({ source: button });
                await drawn();
                const box = popover.getBoundingClientRect();
                const isInside = box.left >= 0 && box.right <= innerWidth && box.top >= 0 && box.bottom <= innerHeight;
                const isColumn = box.height > 2 * box.width;
                if (!isInside || isColumn) errors.push(`${kind} ${block}: ${[box.left, box.right, box.top, box.bottom].map(Math.round)}`);
                popover.hidePopover();
              }
            }
          }
          return errors;
        }
        """;

    /// <summary>
    /// A popover stays inside the window, also at its right and lower edge, and does not shrink to a narrow column there.
    /// </summary>
    /// <param name="name">The report.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="cancellationToken">The test's timeout token.</param>
    [Test]
    [Arguments(ReportBrowser.SecurityViews, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.SecurityViews, 1280)]
    [Arguments(ReportBrowser.NsgRules, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.NsgRules, 1280)]
    [Arguments(ReportBrowser.Insights, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.ResourceViews, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.NetworkNames, ReportBrowser.PreviewWidth)]
    [Arguments(ReportBrowser.NetworkNames, 1280)]
    public async Task Popovers_StayInsideTheWindow(string name, int width, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(name, scripts: true, width: width, cancellationToken: cancellationToken);
        await report.Page.SetViewportSizeAsync(width, 800);

        (await report.Page.EvaluateAsync<string[]>(UnreadablePopovers)).Should().BeEmpty();
    }

    [Test]
    public async Task IdentityChip_ShowsTheIdOnHover_AndAClickKeepsItOpen(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-azurerm_subscription-demo", cancellationToken: cancellationToken);
        var page = report.Page;
        await OpenCardAsync(page, "r-azurerm_subscription-demo");
        var chip = page.Locator("#r-azurerm_subscription-demo td button[interestfor^=idp-]").First;
        var popover = await PopoverOfAsync(page, chip);

        await chip.HoverAsync();

        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        (await popover.InnerTextAsync()).Should().Contain("12345678-1234-1234-1234-123456789012");
        (await page.GetByRole(AriaRole.Group, new PageGetByRoleOptions { Name = "ID of Production" }).IsVisibleAsync()).Should().BeTrue();

        await chip.ClickAsync();
        (await popover.IsVisibleAsync()).Should().BeTrue(because: "a click after hovering shows the popover, it does not toggle it closed");
    }

    [Test]
    public async Task FindingsMarker_ShowsRuleSeverityAndMessageOnHover(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-azurerm_storage_account-logs", cancellationToken: cancellationToken);
        var page = report.Page;
        var marker = page.Locator("#r-azurerm_storage_account-logs th button[interestfor^=fnd-]");
        (await marker.CountAsync()).Should().Be(1);
        (await marker.GetAttributeAsync("aria-label")).Should().Be("Medium, 1 finding on min_tls_version, show details");
        var popover = await PopoverOfAsync(page, marker);

        await marker.HoverAsync();

        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        var text = await popover.InnerTextAsync();
        text.Should().Contain("Medium").And.Contain("CKV_AZURE_2").And.Contain("Storage account should enforce TLS 1.2.");
        (await page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Findings on min_tls_version" }).IsVisibleAsync()).Should().BeTrue();
        (await page.Locator("#r-azurerm_storage_account-logs table.findings").InnerTextAsync()).Should().Contain("CKV_AZURE_2", because: "the findings table stays");
    }

    [Test]
    public async Task LargeValueLink_ShowsABoundedPreviewOnHover_AndStillLinksToTheValue(CancellationToken cancellationToken)
    {
        const string Card = "r-azurerm_api_management_api_operation-get_profile";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: Card, cancellationToken: cancellationToken);
        var page = report.Page;
        await OpenCardAsync(page, Card);
        var link = page.Locator($"#{Card} td a[interestfor^=lvp-]").First;
        var popover = await PopoverOfAsync(page, link);

        await link.HoverAsync();

        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        (await popover.Locator("pre code > span").CountAsync()).Should().BeLessThanOrEqualTo(6);
        (await popover.InnerTextAsync()).Should().Contain("\"displayName\": \"Example Policy\"").And.Contain("more; follow the link");
        (await page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Preview of policy_content" }).IsVisibleAsync()).Should().BeTrue();

        var target = await link.GetAttributeAsync("href");
        target.Should().StartWith("#lv-");
        await link.ClickAsync();
        page.Url.Should().EndWith(target, because: "a click still goes to the full value");
    }

    [Test]
    public async Task PortValue_ExplainsTheWellKnownPortOnHover(CancellationToken cancellationToken)
    {
        const string Card = "r-azapi_resource-container_app";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: Card, cancellationToken: cancellationToken);
        var page = report.Page;
        await OpenCardAsync(page, Card);
        var port = page.Locator($"#{Card} td button[interestfor^=pt-]").First;
        (await port.GetAttributeAsync("aria-label")).Should().Be("8080, explain port");
        var popover = await PopoverOfAsync(page, port);

        await port.HoverAsync();

        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        (await popover.InnerTextAsync()).Should().Be("8080 HTTP, common alternative port");
        (await page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Port 8080" }).IsVisibleAsync()).Should().BeTrue();
    }

    [Test]
    [Arguments("#r-azapi_resource-container_app", "td button[interestfor^=pt-]")]
    [Arguments("#r-azurerm_storage_account-logs", "th button[interestfor^=fnd-]")]
    [Arguments("#r-azurerm_subscription-demo", "td button[interestfor^=idp-]")]
    [Arguments("#r-azurerm_api_management_api_operation-get_profile", "td a[interestfor^=lvp-]")]
    public async Task Popovers_OpenOnKeyboardFocus(string card, string invoker, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: card[1..], cancellationToken: cancellationToken);
        var page = report.Page;
        await OpenCardAsync(page, card[1..]);
        var element = page.Locator($"{card} {invoker}").First;
        var popover = await PopoverOfAsync(page, element);
        await page.Mouse.MoveAsync(0, 0);

        await element.FocusAsync();

        await popover.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = PopoverWait });
        await page.Keyboard.PressAsync("Escape");
        (await popover.IsVisibleAsync()).Should().BeFalse(because: "Escape closes a popover");
    }

    /// <summary>
    /// Opens a resource card that starts closed.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="card">The card's id.</param>
    /// <returns>A task.</returns>
    private static async Task OpenCardAsync(IPage page, string card)
        => await page.Locator($"#{card} > details").EvaluateAsync("details => { details.open = true; }");

    /// <summary>
    /// Returns an invoker's popover, after checking that it is closed and the invoker has an accessible name.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="invoker">The invoker.</param>
    /// <returns>The popover.</returns>
    private static async Task<ILocator> PopoverOfAsync(IPage page, ILocator invoker)
    {
        var id = await invoker.GetAttributeAsync("interestfor");
        id.Should().NotBeNullOrEmpty();
        var name = await invoker.EvaluateAsync<string>("e => e.getAttribute('aria-label') || e.textContent");
        name.Should().NotBeNullOrWhiteSpace();
        var popover = page.Locator("#" + id);
        (await popover.IsVisibleAsync()).Should().BeFalse();
        return popover;
    }
}
