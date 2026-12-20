using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the report script, in Chromium with scripts enabled: search, copy and keyboard navigation (the
/// three things CSS cannot do, §2.5). The script runs only when its hash matches the report's CSP, so every test here
/// also checks the hash; any network request or script error fails the test.
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.4, §3.6).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelLimiter<BrowserLimit>]
public class HtmlScriptTests
{
    [Test]
    public async Task ExpandAll_SetsEachCardsOpenState_AndEachCardCanStillBeToggled(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;
        const string Cards = "() => Array.from(document.querySelectorAll('.changes article.resource > details'))";
        var rendered = await page.EvaluateAsync<bool[]>(Cards + ".map(d => d.open)");
        rendered.Should().Contain(false).And.Contain(true);
        var card = page.Locator("#r-azurerm_storage_account-data > details");
        var content = page.Locator("#r-azurerm_storage_account-data > details > div > p").First;
        (await content.IsVisibleAsync()).Should().BeFalse();

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").ClickAsync();

        (await page.EvaluateAsync<bool[]>(Cards + ".map(d => d.open)")).Should().AllSatisfy(open => open.Should().BeTrue());
        (await content.IsVisibleAsync()).Should().BeTrue();
        await page.Keyboard.PressAsync("Escape");
        await page.Locator("#r-azurerm_storage_account-data > details > summary").ClickAsync();
        (await card.EvaluateAsync<bool>("d => d.open")).Should().BeFalse();
        (await content.IsVisibleAsync()).Should().BeFalse(because: "the card's own toggle works after Expand all, and what it shows matches its state");

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-closed").ClickAsync();
        (await page.EvaluateAsync<bool[]>(Cards + ".map(d => d.open)")).Should().AllSatisfy(open => open.Should().BeFalse());
        await page.Keyboard.PressAsync("Escape");
        await page.Locator("#r-azurerm_storage_account-data > details > summary").ClickAsync();
        (await content.IsVisibleAsync()).Should().BeTrue(because: "the card's own toggle works after Collapse all");
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-closed").ClickAsync();
        (await content.IsVisibleAsync()).Should().BeFalse(because: "a click on the checked option applies it again");
        await page.Keyboard.PressAsync("Escape");

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-default").ClickAsync();
        (await page.EvaluateAsync<bool[]>(Cards + ".map(d => d.open)")).Should().Equal(rendered, because: "As rendered restores each card's written state");
    }

    [Test]
    public async Task Search_FiltersCardsNavigatorAndLiveCount(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;
        var search = page.Locator("#search");
        (await search.IsVisibleAsync()).Should().BeTrue(because: "the script shows the search field");

        await search.FillAsync("key_vault");

        var visible = await page.EvaluateAsync<string[]>(
            "() => Array.from(document.querySelectorAll('.changes article.resource')).filter(e => e.checkVisibility()).map(e => e.dataset.address)");
        visible.Should().NotBeEmpty().And.AllSatisfy(address => address.Should().Contain("key_vault"));
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(visible.Length);
        (await BrowserProbes.VisibleCountAsync(page, ".navigator li[data-action]")).Should().Be(visible.Length);

        await search.PressAsync("Escape");
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(41);
    }

    [Test]
    public async Task Search_ShowsAMatchingChildAsACardOfItsOwn(CancellationToken cancellationToken)
    {
        // Default preview width: the navigator is hidden, so the card itself has to show.
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.Locator("#search").FillAsync("azurerm_subnet.db");

        (await page.Locator("#r-module-network-azurerm_subnet-db > details > summary").IsVisibleAsync()).Should().BeTrue(because: "the match shows although its parent card starts closed");
        await page.Locator("#r-module-network-azurerm_subnet-db > details > summary").ClickAsync();
        (await page.Locator("#r-module-network-azurerm_subnet-db > details > div > p").First.IsVisibleAsync()).Should().BeTrue();
        (await page.Locator("#r-module-network-azurerm_virtual_network-spoke > details > summary").IsVisibleAsync()).Should().BeFalse(because: "the parent does not match");
        (await page.Locator("#r-module-network-azurerm_subnet-app > details > summary").IsVisibleAsync()).Should().BeFalse();
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(1);
    }

    [Test]
    public async Task Search_TreatsTheQueryAsText(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;

        await page.Locator("#search").FillAsync("<img src=x>.*(");

        (await BrowserProbes.ShownCountAsync(page)).Should().Be(0);
        (await page.Locator("img").CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task CopyButton_CopiesTheAddress(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, fragment: "r-azurerm_storage_account-logs", cancellationToken: cancellationToken);
        var page = report.Page;
        await report.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        var button = page.Locator("#r-azurerm_storage_account-logs [data-copy-button]").First;

        await button.ClickAsync();

        await Microsoft.Playwright.Assertions.Expect(button).ToHaveTextAsync("✓");
        (await page.EvaluateAsync<string>("() => navigator.clipboard.readText()")).Should().Be("azurerm_storage_account.logs");
    }

    [Test]
    public async Task CopyButton_FallsBackToTheSelection_WhenTheClipboardApiIsRefused(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, fragment: "r-azurerm_storage_account-logs", cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => { navigator.clipboard.writeText = () => Promise.reject(new DOMException('refused', 'NotAllowedError')); }");
        var button = page.Locator("#r-azurerm_storage_account-logs [data-copy-button]").First;

        await button.ClickAsync();

        await Microsoft.Playwright.Assertions.Expect(button).Not.ToHaveTextAsync("📋");
        (await button.InnerTextAsync()).Should().BeOneOf("✓", "Ctrl+C");
        (await page.EvaluateAsync<string>("() => window.getSelection().toString()")).Should().Be("azurerm_storage_account.logs");
    }

    [Test]
    public async Task Keyboard_JAndKMoveBetweenVisibleResources_AndEToggles(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;
        var focusedCard = "() => document.activeElement.closest('article.resource')?.id";

        await page.Keyboard.PressAsync("j");
        (await page.EvaluateAsync<string>(focusedCard)).Should().Be("r-azurerm_resource_group-core");
        await page.Keyboard.PressAsync("j");
        (await page.EvaluateAsync<string>(focusedCard)).Should().Be("r-azurerm_storage_account-logs");
        await page.Keyboard.PressAsync("k");
        (await page.EvaluateAsync<string>(focusedCard)).Should().Be("r-azurerm_resource_group-core");

        await page.Keyboard.PressAsync("e");
        (await page.Locator("#r-azurerm_resource_group-core > details").GetAttributeAsync("open")).Should().NotBeNull();

        await page.Keyboard.PressAsync("/");
        (await page.EvaluateAsync<string>("() => document.activeElement.id")).Should().Be("search");
        await page.Keyboard.PressAsync("j");
        (await page.Locator("#search").InputValueAsync()).Should().Be("j", because: "keys typed into the search field are text");
    }

    [Test]
    public async Task Keyboard_SkipsResourcesHiddenByAFilter(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: true, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-create").UncheckAsync();
        await page.Keyboard.PressAsync("Escape");

        await page.Keyboard.PressAsync("j");

        (await page.EvaluateAsync<string>("() => document.activeElement.closest('article.resource')?.id")).Should().Be("r-azurerm_storage_account-data");
    }
}
