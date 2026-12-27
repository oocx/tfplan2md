using AwesomeAssertions;
using Microsoft.Playwright;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Behaviour tests of the traffic matrix and the access tree in Chromium: without scripts, by keyboard, at the width of
/// the PR Artifact in both colour modes, and in print.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 6 and 7, All views).
/// </summary>
[Category("Browser")]
[Timeout(BrowserLimit.TestTimeout)]
[ParallelGroup(BrowserLimit.Group)]
[ParallelLimiter<BrowserLimit>]
public class HtmlSecurityViewBrowserTests
{
    private const string OpenAll = "() => document.querySelectorAll('article details, .access-tree details').forEach(details => { details.open = true; })";

    /// <summary>Compares the colour of every visible text of both views with all fills below it.</summary>
    private const string UnreadableTexts =
        """
        () => {
          const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
          const rgb = colors => { canvas.clearRect(0, 0, 1, 1); for (const c of colors) { canvas.fillStyle = c; canvas.fillRect(0, 0, 1, 1); } return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3); };
          const light = c => { const [r, g, b] = c.map(v => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
          const fills = e => e ? [...fills(e.parentElement), getComputedStyle(e).backgroundColor] : ['white'];
          return [...document.querySelectorAll(':is(.traffic-matrix, .access-tree) *')].filter(e => e.checkVisibility() && [...e.childNodes].some(n => n.nodeType === 3 && /[a-z0-9]/i.test(n.textContent))).flatMap(e => {
            const below = fills(e), back = light(rgb(below)), front = light(rgb([...below, getComputedStyle(e).color]));
            const ratio = (Math.max(back, front) + 0.05) / (Math.min(back, front) + 0.05);
            return ratio < 4.5 ? [`${e.textContent}: ${ratio.toFixed(2)}`] : [];
          });
        }
        """;

    /// <summary>Returns the scopes that look different from those that no identity reaches.</summary>
    private const string MarkedScopes = "() => [...document.querySelectorAll('.access-tree .scope')].filter(scope => getComputedStyle(scope).boxShadow !== 'none').map(scope => scope.querySelector('code').textContent.trim())";

    [Test]
    [Arguments(ColorScheme.Light)]
    [Arguments(ColorScheme.Dark)]
    public async Task PreviewWidth_FitsTheWindow_WithReadableContrast(ColorScheme colors, CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.SecurityViews, scripts: false, width: ReportBrowser.PreviewWidth, colors: colors, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);
        await page.Locator("#ax-2").CheckAsync();

        (await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(ReportBrowser.PreviewWidth);
        (await page.EvaluateAsync<string[]>(UnreadableTexts)).Should().BeEmpty();
        (await page.EvaluateAsync<int>("() => [...document.querySelectorAll('.traffic-matrix th')].filter(name => name.scrollWidth > name.clientWidth + 1).length")).Should().Be(0, because: "no name covers a result");
    }

    [Test]
    public async Task Identity_IsSelectedByKeyboard_WithoutScripts(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.SecurityViews, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        (await page.EvaluateAsync<string[]>(MarkedScopes)).Should().BeEmpty();
        (await BrowserProbes.VisibleCountAsync(page, ".access-tree [data-w]")).Should().Be(0);

        // Every identity of the list has its own place in the style sheet.
        var identities = await page.Locator(".access-tree input").CountAsync();
        identities.Should().BeGreaterThan(5);
        await page.Locator("#ax-0").FocusAsync();
        for (var index = 1; index < identities; index++)
        {
            await page.Keyboard.PressAsync("ArrowRight");

            (await page.Locator($"#ax-{index}").IsCheckedAsync()).Should().BeTrue();
            var expected = await page.EvaluateAsync<string[]>($$"""() => [...document.querySelectorAll('.access-tree .scope')].filter(scope => scope.closest('[data-r~="{{index}}"]')).map(scope => scope.querySelector('code').textContent.trim())""");
            (await page.EvaluateAsync<string[]>(MarkedScopes)).Should().Equal(expected);
            (await page.EvaluateAsync<int>($"() => [...document.querySelectorAll('.access-tree [data-w]')].filter(line => line.checkVisibility() !== (line.dataset.w === '{index}')).length")).Should().Be(0);
        }
    }

    [Test]
    public async Task Result_OpensItsRule_ByKeyboardAndClick(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.SecurityViews, scripts: false, width: ReportBrowser.PreviewWidth, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);
        var result = page.Locator(".traffic-matrix td button").Nth(2);

        await result.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        (await page.Locator("[popover]:popover-open").First.InnerTextAsync()).Should().Contain("rule");
        (await result.EvaluateAsync<bool>("button => button.getBoundingClientRect().left >= button.closest('tr').firstElementChild.getBoundingClientRect().right - 1")).Should().BeTrue(because: "the names that stay in view do not cover the selected result");
    }

    [Test]
    public async Task Print_ShowsTheWholeMatricesAndTheTree(CancellationToken cancellationToken)
    {
        await using var report = await ReportBrowser.OpenAsync(ReportBrowser.SecurityViews, scripts: false, cancellationToken: cancellationToken);
        var page = report.Page;
        await page.EvaluateAsync(OpenAll);

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        await page.SetViewportSizeAsync(700, 1000);

        (await BrowserProbes.VisibleCountAsync(page, ".traffic-matrix td button")).Should().BeGreaterThan(40, because: "the results are buttons, but not controls");
        (await BrowserProbes.VisibleCountAsync(page, ".access-tree .scope")).Should().BeGreaterThan(5);
        (await page.EvaluateAsync<int>("() => [...document.querySelectorAll(':is(.traffic-matrix, .access-tree) *')].filter(part => part.checkVisibility() && part.getBoundingClientRect().right > innerWidth + 1).length")).Should().Be(0);
    }
}
