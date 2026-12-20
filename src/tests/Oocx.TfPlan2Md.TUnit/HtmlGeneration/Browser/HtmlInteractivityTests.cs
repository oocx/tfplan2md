using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the report's CSS-only interactivity, in Chromium with scripts disabled: each technique of
/// §3.5.1 works without the script (R5), and any network request fails the test (R4).
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1, §3.6).
/// </summary>
[Category("Browser")]
public class HtmlInteractivityTests
{
    /// <summary>The resources of the demo, merged children included.</summary>
    private const int DemoResources = 41;

    /// <summary>The cards of the demo's resource changes.</summary>
    private const string Cards = ".changes article.resource";

    [Test]
    public async Task ActionFilter_HidesCardsNavigatorEntriesAndTally_AndTheLiveCountFollows()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400);
        var page = report.Page;
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(DemoResources);

        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-create").UncheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, Cards + "[data-action=create]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, ".navigator li[data-action=create]")).Should().Be(0);
        (await page.Locator(Cards + "[data-action=create]").CountAsync()).Should().BeGreaterThan(0, because: "filtered content stays in the document");
        var visibleCards = await BrowserProbes.VisibleCountAsync(page, Cards);
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(visibleCards, because: "the live count counts what the filters show");
        visibleCards.Should().BeLessThan(DemoResources - 20);
    }

    [Test]
    public async Task ShowAll_ResetsTheFilters()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-update").UncheckAsync();
        await page.Locator("#ft-0").UncheckAsync();

        await page.Locator("#filters button[type=reset]").ClickAsync();

        (await page.Locator("#fa-update").IsCheckedAsync()).Should().BeTrue();
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(DemoResources);
    }

    [Test]
    public async Task FindingsFilter_ShowsOnlyResourcesWithFindings()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#ff").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, Cards + ":not([data-findings])")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, Cards + "[data-findings]")).Should().BeGreaterThan(0);
    }

    [Test]
    public async Task ModuleProviderAndTypeFilters_HideTheirResources()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        var moduleSlot = await page.Locator("section.module:has(#mh-module-network)").GetAttributeAsync("data-fm");
        await page.Locator("#fm-" + moduleSlot).UncheckAsync();
        var typeSlot = await page.Locator("#r-azurerm_resource_group-core").GetAttributeAsync("data-ft");
        await page.Locator("#ft-" + typeSlot).UncheckAsync();
        var providerSlot = await page.Locator("#r-azuread_user-platform_admin").GetAttributeAsync("data-fp");
        await page.Locator("#fp-" + providerSlot).UncheckAsync();

        (await page.Locator("#m-module-network").IsVisibleAsync()).Should().BeFalse();
        (await BrowserProbes.VisibleCountAsync(page, $"{Cards}[data-ft=\"{typeSlot}\"]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, $"{Cards}[data-fp=\"{providerSlot}\"]")).Should().Be(0);
        (await page.Locator("#r-azurerm_storage_account-logs").IsVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task Verdict_IsNeverFiltered()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        foreach (var checkbox in await page.Locator("#filters input[type=checkbox][checked]").AllAsync())
        {
            await checkbox.UncheckAsync();
        }

        (await BrowserProbes.ShownCountAsync(page)).Should().Be(0);
        (await page.Locator(".verdict").IsVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task ExpandAllAndCollapseAll_OverrideEveryCard()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        var closedAddress = page.Locator("#r-azurerm_storage_account-data > details > div > p").First;
        var openAddress = page.Locator("#r-azurerm_storage_account-logs > details > div > p").First;
        (await closedAddress.IsVisibleAsync()).Should().BeFalse();

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        (await closedAddress.IsVisibleAsync()).Should().BeTrue();

        await page.Locator("#xs-closed").CheckAsync();
        (await openAddress.IsVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task ChangedOnly_HidesUnchangedRows()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.DemoWithUnchanged, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        var unchanged = await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]");
        unchanged.Should().BeGreaterThan(0);

        await page.Locator("#xc").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, "tr[data-change=changed]")).Should().BeGreaterThan(0);
    }

    [Test]
    public async Task ChangedOnly_IsOfferedOnlyWhenThereAreUnchangedRows()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);

        (await report.Page.Locator("#xc").CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task DiffLayout_SideBySide_PutsRemovedLinesLeftOfAddedLines()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_key_vault_secret-audit_policy");
        var page = report.Page;
        await page.Locator("#r-module-security-azurerm_key_vault_secret-audit_policy > details > summary").ClickAsync();
        await page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 > summary").ClickAsync();
        var removed = page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 [data-hunk] del").First;
        var added = page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 [data-hunk] ins").First;
        var inlineRemoved = await removed.BoundingBoxAsync();
        var inlineAdded = await added.BoundingBoxAsync();
        inlineAdded!.Y.Should().BeGreaterThan(inlineRemoved!.Y, because: "inline, the added line follows the removed one");

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xd-split").CheckAsync();
        await page.Keyboard.PressAsync("Escape");

        var splitRemoved = await removed.BoundingBoxAsync();
        var splitAdded = await added.BoundingBoxAsync();
        splitAdded!.Y.Should().BeApproximately(splitRemoved!.Y, 1, because: "side by side, the pair shares a row");
        splitAdded.X.Should().BeGreaterThan(splitRemoved.X + splitRemoved.Width - 1);
        (await added.Locator("mark").InnerTextAsync()).Should().Be("critical", because: "the changed word is highlighted");
    }

    [Test]
    public async Task FullView_OpensTheLargeValueAsAModalDialog_AndCloses()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_key_vault_secret-audit_policy");
        var page = report.Page;
        await page.Locator("#r-module-security-azurerm_key_vault_secret-audit_policy > details > summary").ClickAsync();
        await page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 > summary").ClickAsync();
        var dialog = page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 dialog");
        (await dialog.Locator("pre").IsVisibleAsync()).Should().BeTrue(because: "the closed dialog shows the value in place");

        await page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0 button[command=show-modal]").ClickAsync();
        (await page.EvaluateAsync<bool>("() => document.querySelector('#lv-module-security-azurerm_key_vault_secret-audit_policy-0 dialog').matches(':modal')")).Should().BeTrue();
        var box = await dialog.BoundingBoxAsync();
        box!.Width.Should().BeGreaterThan(900);

        await dialog.Locator("button[command=close]").ClickAsync();
        (await page.EvaluateAsync<bool>("() => document.querySelector('#lv-module-security-azurerm_key_vault_secret-audit_policy-0 dialog').open")).Should().BeFalse();
        (await dialog.Locator("pre").IsVisibleAsync()).Should().BeTrue();
    }

    [Test]
    public async Task IdentityChip_OpensAPopoverWithTheId()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-azurerm_subscription-demo");
        var page = report.Page;
        await page.Locator("#r-azurerm_subscription-demo > details > summary").ClickAsync();
        var chip = page.Locator("#r-azurerm_subscription-demo td button[popovertarget]").First;
        var popover = page.Locator("#" + await chip.GetAttributeAsync("popovertarget"));
        (await popover.IsVisibleAsync()).Should().BeFalse();

        await chip.ClickAsync();

        (await popover.IsVisibleAsync()).Should().BeTrue();
        (await popover.InnerTextAsync()).Should().Contain("12345678-1234-1234-1234-123456789012");
        var chipBox = await chip.BoundingBoxAsync();
        var popoverBox = await popover.BoundingBoxAsync();
        var gapBelow = Math.Abs(popoverBox!.Y - (chipBox!.Y + chipBox.Height));
        var gapAbove = Math.Abs(chipBox.Y - (popoverBox.Y + popoverBox.Height));
        Math.Min(gapBelow, gapAbove).Should().BeLessThan(20, because: "anchor positioning places the popover next to its button (below, or above near the bottom)");
    }

    [Test]
    public async Task FullIdButton_ShowsTheRawResourceId()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        await page.Keyboard.PressAsync("Escape");
        var button = page.Locator("td button[aria-label='Show full ID']").First;

        await button.ClickAsync();

        var popover = page.Locator("#" + await button.GetAttributeAsync("popovertarget"));
        (await popover.Locator("code[data-copy]").InnerTextAsync()).Should().StartWith("/subscriptions/");
        (await BrowserProbes.ComputedStyleAsync(page, "code[data-copy]", "user-select")).Should().Be("all");
    }

    [Test]
    public async Task ThemeRadios_OverrideTheColorScheme()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        var light = await BrowserProbes.ComputedStyleAsync(page, "body", "background-color");

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xt-dark").CheckAsync();

        (await BrowserProbes.ComputedStyleAsync(page, "html", "color-scheme")).Should().Be("dark");
        (await BrowserProbes.ComputedStyleAsync(page, "body", "background-color")).Should().NotBe(light);
    }

    [Test]
    public async Task Print_OpensEverySectionAndShowsFilteredResources()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-update").UncheckAsync();
        await page.Keyboard.PressAsync("Escape");

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });

        (await page.Locator("#r-azurerm_storage_account-data > details > div > p").First.IsVisibleAsync()).Should().BeTrue();
        (await page.Locator(".toolbar").IsVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task FindInPage_OpensTheClosedSectionsAroundTheMatch()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: ":~:text=log%20old%20activity");
        var page = report.Page;

        await Expect(page.Locator("#r-module-security-azurerm_key_vault_secret-audit_policy > details")).ToHaveAttributeAsync("open", string.Empty);
        await Expect(page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0")).ToHaveAttributeAsync("open", string.Empty);
    }

    [Test]
    public async Task ScrollSpy_HighlightsTheNavigatorLinkOfTheSectionInView()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, fragment: "r-module-security-azurerm_key_vault-main");
        var page = report.Page;

        await Expect(page.Locator(".navigator a[href='#r-module-security-azurerm_key_vault-main']")).ToHaveCSSAsync("font-weight", "600");
    }

    [Test]
    public async Task Toolbar_StaysInViewWhileScrolling()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_role_assignment-obsolete");
        var page = report.Page;

        var box = await page.Locator(".toolbar").BoundingBoxAsync();

        box!.Y.Should().BeApproximately(0, 1);
    }

    [Test]
    public async Task WithoutScripts_SearchAndKeyboardHelpStayHidden_AndNoCopyButtons()
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false);
        var page = report.Page;

        (await page.Locator("#search").IsVisibleAsync()).Should().BeFalse();
        (await page.Locator("#keys").CountAsync()).Should().Be(1);
        (await page.Locator("[data-copy-button]").CountAsync()).Should().Be(0);
    }

    /// <summary>Gets Playwright's web-first assertions for a locator.</summary>
    /// <param name="locator">The locator.</param>
    /// <returns>The assertions.</returns>
    private static ILocatorAssertions Expect(ILocator locator) => Microsoft.Playwright.Assertions.Expect(locator);
}
