using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the network map, the Conditional Access flow and the lifecycle timeline in Chromium: without
/// scripts, by keyboard, on a phone in both colour modes, and in print.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5, 8 and 9, All views).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlResourceViewBrowserTests
{
    /// <summary>Opens every card and table.</summary>
    private const string OpenAll = "() => document.querySelectorAll('article details').forEach(details => { details.open = true; })";

    /// <summary>
    /// Compares the colours of every text of a drawing with the fill below it. The text of a bar is on the bar, all other
    /// text on the page.
    /// </summary>
    private const string UnreadableTexts =
        """
        () => {
          const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
          const rgb = (...colors) => { canvas.clearRect(0, 0, 1, 1); for (const c of colors) { canvas.fillStyle = c; canvas.fillRect(0, 0, 1, 1); } return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3); };
          const light = c => { const [r, g, b] = c.map(v => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
          const page = getComputedStyle(document.querySelector('.stacked').closest('article')).backgroundColor;
          return [...document.querySelectorAll('.scale-drawing text')].filter(text => text.textContent.length > 0).flatMap(text => {
            const bar = text.parentElement.dataset.kind ? [getComputedStyle(text.parentElement.querySelector('rect')).fill] : [];
            const back = light(rgb('white', page, ...bar)), front = light(rgb('white', page, ...bar, getComputedStyle(text).fill));
            const ratio = (Math.max(back, front) + 0.05) / (Math.min(back, front) + 0.05);
            return ratio < 4.5 ? [`${text.textContent}: ${ratio.toFixed(2)}`] : [];
          });
        }
        """;

    [Test]
    [Arguments(ColorScheme.Light)]
    [Arguments(ColorScheme.Dark)]
    public async Task Phone_FitsTheScreen_WithReadableContrast(ColorScheme colors, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: false, width: 390, colors: colors, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);

        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(390);
        (await page.EvaluateAsync<string[]>(UnreadableTexts)).Should().BeEmpty();
        (await BrowserProbes.ContrastAsync(page, ".flow ins")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, ".flow del")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, ".flow p")).Should().BeGreaterThanOrEqualTo(4.5);
        (await BrowserProbes.ContrastAsync(page, ".remarks li")).Should().BeGreaterThanOrEqualTo(4.5);

        // The steps are below each other, in the order of the text.
        var steps = await page.EvaluateAsync<double[]>("() => [...document.querySelector('.flow').children].map(step => step.getBoundingClientRect().top)");
        steps.Should().HaveCount(4).And.BeInAscendingOrder();
        (await BrowserProbes.ComputedStyleAsync(page, ".stacked td del code", "display")).Should().Be("inline", because: "the line through a removed value must reach it");
        (await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.stacked[data-c2=Range] td'), '::before').content")).Should().Contain("Range", because: "each cell shows the name of its column");
    }

    /// <summary>
    /// The sign of a new or removed entry in the policy flow stands on the line on which its name starts.
    /// </summary>
    [Test]
    [Arguments(390)]
    [Arguments(1000)]
    [Arguments(1280)]
    public async Task Sign_StaysWithTheName(int width, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: false, width: width, cancellationToken: cancellationToken);
        await report.Page.EvaluateAsync(OpenAll);

        var (count, alone) = (await report.Page.Locator(".flow :is(ins, del) button").CountAsync(), await report.Page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('.flow :is(ins, del)')].filter(entry => /^[➕❌]\s*$/u.test(entry.firstChild.textContent) && entry.children.length > 0).filter(entry => {
              const sign = document.createRange();
              sign.selectNodeContents(entry.firstChild);
              const [name, own] = [entry.querySelector('code').getClientRects()[0], sign.getBoundingClientRect()];
              return Math.abs((name.top + name.bottom) - (own.top + own.bottom)) > 12;
            }).map(entry => entry.textContent)
            """));

        count.Should().BeGreaterThan(2);
        alone.Should().BeEmpty();
    }

    /// <summary>
    /// The title of a storage rule must not look like a part of the closed table of the rule above it.
    /// </summary>
    [Test]
    public async Task NextRule_HasSpaceAboveItsTitle(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: false, cancellationToken: cancellationToken);
        await report.Page.EvaluateAsync(OpenAll);

        var gaps = await report.Page.EvaluateAsync<double[]>(
            """
            () => [false, true].flatMap(isOpen => [...document.querySelectorAll('.scale-drawing ~ :is(details, .remarks)')].filter(table => table.nextElementSibling?.matches('p')).map(table => {
              table.open = isOpen;
              return table.nextElementSibling.getBoundingClientRect().top - table.getBoundingClientRect().bottom;
            }))
            """);

        gaps.Should().HaveCountGreaterThan(4).And.OnlyContain(gap => gap >= 24);
    }

    [Test]
    public async Task Drawing_ScrollsByKeyboard_OnAPhone(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: true, width: 390, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);
        var drawing = page.Locator(".scale-drawing").First;

        // The Tab key reaches the drawing, because Chromium stops at every box that scrolls and has no control inside.
        await page.Locator("article summary").First.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        (await drawing.EvaluateAsync<bool>("drawing => drawing === document.activeElement")).Should().BeTrue();
        await page.Keyboard.PressAsync("ArrowRight");

        await page.WaitForFunctionAsync("() => document.querySelector('.scale-drawing').scrollLeft > 0", null, new PageWaitForFunctionOptions { Timeout = 5000 });
        (await drawing.Locator("svg").GetAttributeAsync("aria-label")).Should().StartWith("Address map of");
    }

    [Test]
    public async Task Table_OpensByKeyboard_WithoutScripts(CancellationToken cancellationToken)
    {
        const string Card = "r-azurerm_virtual_network-lab";
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: false, fragment: Card, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.Locator($"#{Card} > details").EvaluateAsync("details => { details.open = true; }");
        var table = page.Locator($"#{Card} table.stacked").First;
        (await table.IsVisibleAsync()).Should().BeFalse();

        await page.Locator($"#{Card} summary", new PageLocatorOptions { HasText = "Show as table" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        (await table.IsVisibleAsync()).Should().BeTrue();
        (await table.InnerTextAsync()).Should().Contain("bastion", because: "the drawing cannot show a subnet outside the address space");
    }

    [Test]
    public async Task Print_ShowsTheWholeDrawings(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.ResourceViews, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        await page.SetViewportSizeAsync(700, 1000);

        (await BrowserProbes.VisibleCountAsync(page, ".flow")).Should().Be(4);
        (await BrowserProbes.VisibleCountAsync(page, ".scale-drawing")).Should().BeGreaterThanOrEqualTo(10);
        (await page.EvaluateAsync<int>("() => [...document.querySelectorAll('.scale-drawing')].filter(drawing => drawing.scrollWidth > drawing.clientWidth + 1).length")).Should().Be(0);
        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth > innerWidth + 1 ? 1 : 0")).Should().Be(0);
    }
}
