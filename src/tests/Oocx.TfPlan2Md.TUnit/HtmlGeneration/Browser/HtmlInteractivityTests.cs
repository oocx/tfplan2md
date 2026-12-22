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
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlInteractivityTests
{
    /// <summary>The resources of the demo, merged children included.</summary>
    private const int DemoResources = 41;

    /// <summary>The cards of the demo's resource changes.</summary>
    private const string Cards = ".changes article.resource";

    [Test]
    public async Task ActionFilter_HidesCardsNavigatorEntriesAndTally_AndTheLiveCountFollows(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, cancellationToken: cancellationToken);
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
    [Arguments("action")]
    [Arguments("type")]
    public async Task Filters_KeepAMatchingChildOfAFilteredParent(string filter, CancellationToken cancellationToken)
    {
        // The demo nests the replaced subnet db in the card of the created virtual network spoke.
        const string Parent = "#r-module-network-azurerm_virtual_network-spoke";
        const string Child = "#r-module-network-azurerm_subnet-db";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, cancellationToken: cancellationToken);
        var page = report.Page;
        var attribute = filter == "action" ? "[data-action=create]" : $"[data-ft=\"{await page.Locator(Parent).GetAttributeAsync("data-ft")}\"]";
        var checkbox = filter == "action" ? "#fa-create" : "#ft-" + await page.Locator(Parent).GetAttributeAsync("data-ft");
        var filteredOut = await page.Locator(Cards + attribute).CountAsync();

        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator(checkbox).UncheckAsync();
        await page.Keyboard.PressAsync("Escape");

        (await page.Locator(Child + " > details > summary").IsVisibleAsync()).Should().BeTrue();
        (await page.Locator(".navigator a[href=\"" + Child + "\"]").IsVisibleAsync()).Should().BeTrue();
        (await page.Locator(Parent + " > details > summary").IsVisibleAsync()).Should().BeFalse();
        (await page.Locator(".navigator a[href=\"" + Parent + "\"]").IsVisibleAsync()).Should().BeFalse();
        (await BrowserProbes.VisibleCountAsync(page, Child)).Should().Be(1);
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(DemoResources - filteredOut, because: "the child is counted and its parent is not");
    }

    [Test]
    public async Task ShowAll_ResetsTheFilters(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-update").UncheckAsync();
        await page.Locator("#ft-0").UncheckAsync();

        await page.Locator("#filters button[type=reset]").ClickAsync();

        (await page.Locator("#fa-update").IsCheckedAsync()).Should().BeTrue();
        (await BrowserProbes.ShownCountAsync(page)).Should().Be(DemoResources);
    }

    [Test]
    public async Task FindingsFilter_ShowsOnlyResourcesWithFindings(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#ff").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, Cards + ":not([data-findings])")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, Cards + "[data-findings]")).Should().BeGreaterThan(0);
    }

    [Test]
    public async Task ModuleProviderAndTypeFilters_HideTheirResources(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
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
    public async Task Verdict_IsNeverFiltered(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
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
    public async Task ExpandAllAndCollapseAll_OverrideEveryCard(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        var closedTable = page.Locator("#r-azurerm_storage_account-data > details > div > table").First;
        var openTable = page.Locator("#r-azurerm_storage_account-logs > details > div > table").First;
        (await closedTable.IsVisibleAsync()).Should().BeFalse();

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        (await closedTable.IsVisibleAsync()).Should().BeTrue();

        await page.Locator("#xs-closed").CheckAsync();
        (await openTable.IsVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task ChangedOnly_HidesUnchangedRows(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.DemoWithUnchanged, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        var unchanged = await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]");
        unchanged.Should().BeGreaterThan(0);
        // Changed rows of the generic attribute tables have no marker; only unchanged rows have one.
        const string ChangedAttributes = ".attr-table tbody tr:not([data-change])";
        var changed = await BrowserProbes.VisibleCountAsync(page, ChangedAttributes);
        changed.Should().BeGreaterThan(0);

        await page.Locator("#xc").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, ChangedAttributes)).Should().Be(changed, because: "the filter hides unchanged rows only");
    }

    [Test]
    public async Task ChangedOnly_HidesUnchangedRulesOfARuleTable(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.DemoWithUnchanged, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        (await BrowserProbes.VisibleCountAsync(page, ".rule-table tr[data-change=unchanged]")).Should().BeGreaterThan(0, because: "unchanged rules are shown with --show-unchanged-values");
        var changedRules = await BrowserProbes.VisibleCountAsync(page, ".rule-table tr:is([data-change=changed], [data-change=added], [data-change=removed])");

        await page.Locator("#xc").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, ".rule-table tr[data-change=unchanged]")).Should().Be(0);
        (await BrowserProbes.VisibleCountAsync(page, ".rule-table tr:is([data-change=changed], [data-change=added], [data-change=removed])")).Should().Be(changedRules);
    }

    /// <summary>
    /// On a narrow screen a rule table becomes one card per rule: the region stays within the viewport and does not
    /// scroll, each card names its columns, and a port still explains itself without the script.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task RuleTable_BecomesCardsOnANarrowScreen_AndItsPortsExplainThemselves(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 480, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xs-open").CheckAsync();
        await page.Keyboard.PressAsync("Escape");
        var region = page.Locator(".rule-table").First;
        await region.ScrollIntoViewIfNeededAsync();

        var overflow = await region.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth");
        var regionFits = await region.EvaluateAsync<bool>("e => e.getBoundingClientRect().right <= window.innerWidth");
        var rowDisplay = await region.Locator("tbody tr").First.EvaluateAsync<string>("e => getComputedStyle(e).display");
        var label = await region.Locator("td[data-label]").First.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content");
        overflow.Should().BeFalse(because: "a rule card fits the narrow region");
        regionFits.Should().BeTrue(because: "the region itself stays within the viewport");
        rowDisplay.Should().Be("grid", because: "each rule is a card");
        label.Should().NotBe("none", because: "each line of a card names its column");
        (await region.GetAttributeAsync("tabindex")).Should().Be("0", because: "keyboard users can scroll the region");

        var port = page.Locator(".rule-table button[popovertarget^=pt-]").First;
        var target = await port.GetAttributeAsync("popovertarget");
        await port.ClickAsync();
        (await page.Locator("#" + target).IsVisibleAsync()).Should().BeTrue(because: "a port in a rule table opens its explanation without the script");
    }

    /// <summary>
    /// In an NSG rule card the source and destination ports are lines of their own, and every label fits beside its
    /// value.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task NsgRuleCard_NamesItsPortLines_AndItsLabelsFit(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.NsgRules, scripts: false, width: 480, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
        var region = page.Locator(".rule-table").First;

        (await region.Locator("tbody tr").First.EvaluateAsync<string>("e => getComputedStyle(e).display")).Should().Be("grid", because: "each rule is a card");
        foreach (var label in new[] { "Source ports", "Destination ports" })
        {
            var cell = region.Locator($"td[data-label='{label}']").First;
            (await cell.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content")).Should().Be($"\"{label}\"");
        }

        var overlaps = await region.EvaluateAsync<string[]>(
            """
            e => [...e.querySelectorAll('td[data-label]')].filter(td => {
              const child = td.firstElementChild;
              if (!child) return false;
              const probe = document.createElement('span');
              probe.textContent = td.dataset.label;
              probe.style.cssText = 'position:absolute;visibility:hidden;white-space:nowrap';
              td.appendChild(probe);
              const width = probe.getBoundingClientRect().width;
              probe.remove();
              return child.getBoundingClientRect().left < td.getBoundingClientRect().left + width;
            }).map(td => td.dataset.label)
            """);
        overlaps.Should().BeEmpty(because: "every card label fits beside its value");
    }

    /// <summary>
    /// A value known only after apply that references a resource is a compact chip, its icon and the reference's short
    /// name, whose popover holds the whole reference.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task KnownAfterApply_IsAChip_WhosePopoverHoldsTheReference(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.PolicyGroups, scripts: false, width: 1000, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
        var chip = page.Locator(".rule-table button[popovertarget^=kaa-]").First;

        (await chip.TextContentAsync()).Should().Be("⏳\u00A0new_a");
        (await chip.GetAttributeAsync("aria-label")).Should().Be("new_a, known after apply, show reference");
        var target = await chip.GetAttributeAsync("popovertarget");
        await chip.ClickAsync();
        var popover = page.Locator("#" + target);
        (await popover.IsVisibleAsync()).Should().BeTrue(because: "the chip opens its popover without the script");
        (await popover.TextContentAsync()).Should().Be("Known after apply: azurerm_ip_group.new_a");
    }

    /// <summary>
    /// On a narrow screen no section widens the page, with everything expanded: outputs, findings, identifier legends, the
    /// summary's type table and the plan inputs wrap or stack their cells.
    /// </summary>
    /// <param name="name">The report.</param>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    [Arguments(ReportBrowser.Demo)]
    [Arguments(ReportBrowser.PolicyGroups)]
    [Arguments("outputs-mixed-plan.json")]
    [Arguments("outputs-with-azure-ids-plan.json")]
    [Arguments("TerraformShow/plan2.json")]
    public async Task NarrowScreen_NothingWidensThePage(string name, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(name, scripts: false, width: 480, cancellationToken: cancellationToken);
        await report.Page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");

        var overflow = await report.Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

        overflow.Should().Be(0, because: "the page itself never scrolls sideways");
    }

    /// <summary>
    /// At the default preview width the demo's application rules fit their card although one rule has a long name.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task ApplicationRuleTable_FitsThePreviewWidth(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1000, cancellationToken: cancellationToken);
        await report.Page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");

        var fits = await report.Page.Locator(".rule-table[aria-label^='Application Rules']").First.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth");

        fits.Should().BeTrue();
    }

    /// <summary>
    /// In the default preview width an NSG rule table is a table that fits its card: change, direction and access are
    /// icons with names, ports have their own columns under the Source and Destination headers, the change column's header
    /// is not shown, and the description is the widest column.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task NsgRuleTable_FitsThePreviewWidth_WithIconsAndAWideDescription(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.NsgRules, scripts: false, width: 1000, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
        var region = page.Locator(".rule-table").First;

        (await region.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth")).Should().BeTrue(because: "the compact table needs no scrolling at the preview width");
        (await region.EvaluateAsync<string>("e => getComputedStyle(e.querySelector('tbody tr')).display")).Should().Be("table-row");
        var change = region.Locator("tbody tr[data-change=changed] td").First.Locator("span[role=img]");
        (await change.GetAttributeAsync("aria-label")).Should().Be("changed", because: "the change icon keeps its word as accessible name");
        (await change.GetAttributeAsync("title")).Should().Be("changed", because: "and as tooltip");
        (await region.Locator("td[data-label=Access] span[role=img][aria-label=Inbound]").CountAsync()).Should().BeGreaterThan(0);
        (await region.Locator("thead th[colspan='2']").AllTextContentsAsync()).Should().Equal(["Source", "Destination"], because: "ports share the header of their addresses");
        (await region.Locator("td[data-label='Source ports']").CountAsync()).Should().BeGreaterThan(0, because: "source ports have a column of their own");
        (await region.Locator("td[data-label='Destination ports']").CountAsync()).Should().BeGreaterThan(0, because: "destination ports have a column of their own");
        var changeHeader = region.Locator("thead th").First;
        (await changeHeader.TextContentAsync()).Should().Be("Change", because: "screen readers still hear the change column's header");
        (await changeHeader.Locator("span").EvaluateAsync<double>("e => e.getBoundingClientRect().width")).Should().BeLessThanOrEqualTo(1, because: "the header text is not shown");
        var widths = await region.EvaluateAsync<double[]>("e => [...e.querySelectorAll('thead th')].map(th => th.getBoundingClientRect().width)");
        var headers = await region.EvaluateAsync<string[]>("e => [...e.querySelectorAll('thead th')].map(th => th.textContent)");
        widths[Array.IndexOf(headers, "Description")].Should().Be(widths.Max(), because: "the description gets the most room");
    }

    /// <summary>
    /// No short value breaks inside itself: every code value without <c>data-wrap</c> (an IP address, CIDR, port,
    /// enum value or name) is one line box, in rule tables and attribute tables, at a narrow and a wide width.
    /// </summary>
    /// <param name="width">The viewport width.</param>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    [Arguments(480)]
    [Arguments(760)]
    [Arguments(1000)]
    public async Task ShortValues_NeverBreakInsideThemselves(int width, CancellationToken cancellationToken)
    {
        foreach (var plan in new[] { ReportBrowser.Demo, ReportBrowser.NsgRules, ReportBrowser.PolicyGroups, ReportBrowser.AzApiViews })
        {
            await using var report = await ReportBrowser.OpenAsync(plan, scripts: false, width: width, cancellationToken: cancellationToken);
            var page = report.Page;
            await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
            var broken = await page.EvaluateAsync<string[]>(
                """
                () => [...document.querySelectorAll('main code:not([data-wrap]):not(pre code)')]
                    .filter(c => c.getClientRects().length > 1)
                    .map(c => c.textContent)
                """);
            var measured = await page.EvaluateAsync<int>("() => document.querySelectorAll('.rule-table code:not([data-wrap])').length");
            broken.Should().BeEmpty(because: $"no short value breaks inside itself at {width}px in {plan}");
            measured.Should().BeGreaterThan(0, because: "the plan has rule tables to measure");
        }
    }

    /// <summary>
    /// "Wrap lines" in the full view wraps the long lines of a value without scripts. It shows only in the full view, and
    /// changes nothing in the card.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task FullView_WrapLines_FitsLongLinesIntoTheDialog(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync("azapi-update-large-values-plan.json", scripts: false, width: 1000, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
        var section = page.Locator(".large-value").First;
        var wrap = section.GetByLabel("Wrap lines");
        const string overflows = "e => e.scrollWidth > e.clientWidth";
        (await wrap.IsVisibleAsync()).Should().BeFalse(because: "the option belongs to the full view");

        await section.Locator("button[command=show-modal]").ClickAsync();
        (await section.Locator("pre").EvaluateAsync<bool>(overflows)).Should().BeTrue(because: "long lines scroll by default");
        await wrap.CheckAsync();
        (await section.Locator("pre").EvaluateAsync<bool>(overflows)).Should().BeFalse(because: "wrapped lines fit");
        var closeGap = await section.Locator("dialog").EvaluateAsync<double>("e => e.getBoundingClientRect().right - e.querySelector('button').getBoundingClientRect().right");
        closeGap.Should().BeLessThan(20, because: "Close stays at the right edge");

        await section.Locator("button[command=close]").ClickAsync();
        (await section.Locator("pre").EvaluateAsync<bool>(overflows)).Should().BeTrue(because: "the card keeps its compact form");
    }

    /// <summary>
    /// The facts of a resource are one aligned list: every value starts at the same position, on the line of its label.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task ResourceFacts_ValuesAlignWithTheirLabels(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.AzApiViews, scripts: false, width: 1000, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");

        var problems = await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('.rule-header')].flatMap(list => {
              const left = list.querySelector('dd').getBoundingClientRect().left;
              return [...list.children].filter(fact => {
                const label = fact.querySelector('dt').getBoundingClientRect();
                const value = fact.querySelector('dd').getBoundingClientRect();
                return Math.abs(value.left - left) > 0.5 || Math.abs(value.top + value.height / 2 - label.top - label.height / 2) > 3;
              }).map(fact => fact.textContent);
            })
            """);
        problems.Should().BeEmpty();
    }

    /// <summary>
    /// The member table, the Microsoft Graph payloads and the provider settings fit their cards at the preview width and
    /// in a narrow window.
    /// </summary>
    /// <param name="width">The viewport width.</param>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    [Arguments(480)]
    [Arguments(1000)]
    public async Task EntraViews_NeedNoSidewaysScrolling(int width, CancellationToken cancellationToken)
    {
        foreach (var plan in new[] { "Html/azuread-views-plan.json", "Html/msgraph-views-plan.json" })
        {
            await using var report = await ReportBrowser.OpenAsync(plan, scripts: false, width: width, cancellationToken: cancellationToken);
            var page = report.Page;
            await page.EvaluateAsync("() => document.querySelectorAll('article details:not(.identifiers)').forEach(d => d.open = true)");

            var problems = await page.EvaluateAsync<string[]>(
                """
                () => [...document.querySelectorAll('.member-table, .payload, .rule-header')]
                    .filter(e => e.scrollWidth > e.clientWidth + 1 || e.getBoundingClientRect().right > e.closest('article').getBoundingClientRect().right + 1)
                    .map(e => e.getAttribute('aria-label') ?? e.textContent)
                """);
            var measured = await page.EvaluateAsync<int>("() => document.querySelectorAll('.member-table, .payload, .rule-header').length");

            problems.Should().BeEmpty(because: $"the views fit at {width}px in {plan}");
            measured.Should().BeGreaterThan(0);
        }
    }

    /// <summary>
    /// The member table hides its icon column's header text, and "Changed attributes only" hides its unchanged members.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task MemberTable_HidesItsIconHeaderAndFollowsChangedOnly(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.AzureAdViewsUnchanged, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('article details:not(.identifiers)').forEach(d => d.open = true)");
        var header = await page.Locator(".member-table th > span[data-hidden]").First.BoundingBoxAsync();
        header!.Width.Should().BeLessThanOrEqualTo(1);
        (await BrowserProbes.VisibleCountAsync(page, ".member-table tr[data-change=unchanged]")).Should().BeGreaterThan(0);

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xc").CheckAsync();

        (await BrowserProbes.VisibleCountAsync(page, ".member-table tr[data-change=unchanged]")).Should().Be(0);
    }

    /// <summary>
    /// The azapi views fit their cards at the preview width and in a narrow window: the page and the list tables need no
    /// scrolling sideways, and no label runs into its value.
    /// </summary>
    /// <param name="width">The viewport width.</param>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    [Arguments(480)]
    [Arguments(1000)]
    public async Task AzApiViews_NeedNoSidewaysScrolling(int width, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.AzApiViews, scripts: false, width: width, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");

        (await page.EvaluateAsync<int>("() => document.querySelectorAll('.payload .rule-table').length")).Should().BeGreaterThan(2, because: "the plan has list tables to measure");
        (await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth")).Should().BeTrue();
        (await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.payload .rule-table, .payload .attr-table')].filter(e => e.scrollWidth > e.clientWidth + 1).map(e => e.getAttribute('aria-label'))"))
            .Should().BeEmpty(because: $"every payload table fits at {width}px");
    }

    [Test]
    public async Task ChangedOnly_IsOfferedOnlyWhenThereAreUnchangedRows(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);

        (await report.Page.Locator("#xc").CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task DiffLayout_SideBySide_PutsRemovedLinesLeftOfAddedLines(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_key_vault_secret-audit_policy", cancellationToken: cancellationToken);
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
    public async Task FullView_OpensTheLargeValueAsAModalDialog_AndCloses(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_key_vault_secret-audit_policy", cancellationToken: cancellationToken);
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
    public async Task IdentityChip_OpensAPopoverWithTheId(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-azurerm_subscription-demo", cancellationToken: cancellationToken);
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
    public async Task FullIdButton_ShowsTheRawResourceId(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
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
    public async Task ThemeRadios_OverrideTheColorScheme(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        var light = await BrowserProbes.ComputedStyleAsync(page, "body", "background-color");

        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xt-dark").CheckAsync();

        (await BrowserProbes.ComputedStyleAsync(page, "html", "color-scheme")).Should().Be("dark");
        (await BrowserProbes.ComputedStyleAsync(page, "body", "background-color")).Should().NotBe(light);
    }

    [Test]
    public async Task Print_OpensEverySectionAndShowsFilteredResources(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=filters]").ClickAsync();
        await page.Locator("#fa-update").UncheckAsync();
        await page.Keyboard.PressAsync("Escape");

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });

        (await page.Locator("#r-azurerm_storage_account-data > details > div > table").First.IsVisibleAsync()).Should().BeTrue();
        (await page.Locator(".toolbar").IsVisibleAsync()).Should().BeFalse();
    }

    [Test]
    public async Task Print_KeepsUnchangedRowsAndFullResourceIds(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.DemoWithUnchanged, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#xc").CheckAsync();
        await page.Keyboard.PressAsync("Escape");
        (await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]")).Should().Be(0);

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });

        (await BrowserProbes.VisibleCountAsync(page, "tr[data-change=unchanged]")).Should().Be(await page.Locator("tr[data-change=unchanged]").CountAsync());
        var fullIds = page.Locator("[popover][data-print]");
        (await fullIds.CountAsync()).Should().BeGreaterThan(0);
        (await BrowserProbes.VisibleCountAsync(page, "[popover][data-print]")).Should().Be(await fullIds.CountAsync());
        (await fullIds.First.InnerTextAsync()).Should().Contain("/subscriptions/");
        (await BrowserProbes.VisibleCountAsync(page, "[popover]:not([data-print])")).Should().Be(0);
    }

    /// <summary>
    /// A printed rule table fits the page, as cards (480 px) and as a table (900 px, with the print layout's fixed columns).
    /// </summary>
    /// <param name="width">The viewport width.</param>
    /// <param name="layout">The expected display of a rule row: <c>grid</c> for a card, <c>table-row</c> for a table.</param>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    [Arguments(480, "grid")]
    [Arguments(900, "table-row")]
    public async Task Print_FitsAWideRuleTableToThePage(int width, string layout, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.NsgRules, scripts: false, width: width, cancellationToken: cancellationToken);
        var page = report.Page;
        var region = page.Locator(".rule-table").First;

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });

        (await region.EvaluateAsync<string>("e => getComputedStyle(e.querySelector('tbody tr')).display")).Should().Be(layout);
        (await region.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth + 1")).Should().BeTrue(because: "a printed rule table has no hidden columns");
        (await region.EvaluateAsync<string>("e => getComputedStyle(e).overflowX")).Should().Be("visible");
        (await region.EvaluateAsync<string>("e => getComputedStyle(e.querySelector('span[role=img]'), '::after').content")).Should().Contain("added", because: "paper shows the name of an icon");
    }

    /// <summary>
    /// A table in a rule-table region whose cells do not name their columns (a role assignment's condition summary and
    /// referenced IDs) stays a table with its headers on a narrow screen; only rule tables become cards.
    /// </summary>
    /// <param name="cancellationToken">The test's cancellation token.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Test]
    public async Task ConditionTables_StayTablesOnANarrowScreen(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ConditionSummary, scripts: false, width: 480, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
        var tables = page.Locator(".rule-table table");

        (await tables.CountAsync()).Should().BeGreaterThan(0);
        var displays = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.rule-table table')].map(t => getComputedStyle(t).display + '/' + getComputedStyle(t.querySelector('thead')).position)");
        displays.Should().AllBe("table/static", because: "a table without column labels keeps its layout and headers");
    }

    [Test]
    [Arguments("xt-light")]
    [Arguments("xt-dark")]
    public async Task DiffMarkers_HaveEnoughContrast(string theme, CancellationToken cancellationToken)
    {
        const string Value = "#lv-module-security-azurerm_key_vault_secret-audit_policy-0";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator("button[popovertarget=view]").ClickAsync();
        await page.Locator("#" + theme).CheckAsync();

        (await BrowserProbes.ContrastAsync(page, Value + " ins", "::before")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, Value + " del", "::before")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, Value + " ins mark")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, Value + " del mark")).Should().BeGreaterThanOrEqualTo(4.5);
    }

    [Test]
    public async Task FindInPage_OpensTheClosedSectionsAroundTheMatch(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: ":~:text=log%20old%20activity", cancellationToken: cancellationToken);
        var page = report.Page;

        await Expect(page.Locator("#r-module-security-azurerm_key_vault_secret-audit_policy > details")).ToHaveAttributeAsync("open", string.Empty);
        await Expect(page.Locator("#lv-module-security-azurerm_key_vault_secret-audit_policy-0")).ToHaveAttributeAsync("open", string.Empty);
    }

    [Test]
    public async Task ScrollSpy_HighlightsTheNavigatorLinkOfTheSectionInView(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, width: 1400, fragment: "r-module-security-azurerm_key_vault-main", cancellationToken: cancellationToken);
        var page = report.Page;

        await Expect(page.Locator(".navigator a[href='#r-module-security-azurerm_key_vault-main']")).ToHaveCSSAsync("font-weight", "600");
    }

    [Test]
    public async Task Toolbar_StaysInViewWhileScrolling(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, fragment: "r-module-security-azurerm_role_assignment-obsolete", cancellationToken: cancellationToken);
        var page = report.Page;

        var box = await page.Locator(".toolbar").BoundingBoxAsync();

        box!.Y.Should().BeApproximately(0, 1);
    }

    [Test]
    public async Task WithoutScripts_SearchAndKeyboardHelpStayHidden_AndNoCopyButtons(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.Demo, scripts: false, cancellationToken: cancellationToken);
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
