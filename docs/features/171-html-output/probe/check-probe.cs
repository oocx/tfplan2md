#:package Microsoft.Playwright@1.57.0
#:property RunAnalyzers=false
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
// A one-off probe tool under docs/, not product code: the repository's analyzer
// gates (maintainability, complexity) are switched off for it.
// Local check of the PR Artifacts probe in headless Chromium, with scripts on and off.
//
// Usage (from the repository root, after make-variants.py):
//   dotnet run docs/features/171-html-output/probe/check-probe.cs -- [probe-dir]
//
// probe-dir defaults to .tmp/171-probe. Writes local-results.md and full-page
// screenshots there. Uses the Chromium that Playwright 1.57 installed for
// src/tools/Oocx.TfPlan2Md.ScreenshotGenerator.
using System.Globalization;
using System.Text;
using Microsoft.Playwright;

var dir = Path.GetFullPath(args.Length > 0 ? args[0] : ".tmp/171-probe");
string[] files =
[
    "pr-artifacts-probe.html",
    "pr-artifacts-probe-csp.html",
    "pr-artifacts-probe-1mb.html",
    "pr-artifacts-probe-3mb.html",
    "pr-artifacts-probe-4mb.html",
];
string[] cells =
[
    "c-css", "j-css", "j-script", "c-has", "j-has", "c-anchor", "j-anchor", "c-popover", "j-popover",
    "j-interest", "j-dialog", "c-details", "j-details", "j-storage", "j-net-img", "j-net-fetch", "j-untilfound",
    "c-lightdark", "c-interp", "c-scrollspy", "c-targetcur", "c-cv", "c-cq", "c-nest", "c-scope", "c-layer",
    "c-open", "c-usel",
];

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
var md = new StringBuilder();
md.AppendLine(CultureInfo.InvariantCulture, $"# Local probe results — Chromium {browser.Version}, {DateTime.Now:yyyy-MM-dd HH:mm}");

foreach (var file in files)
{
    foreach (var js in new[] { true, false })
    {
        var mode = js ? "JS on" : "JS off";
        await using var context = await browser.NewContextAsync(new()
        {
            JavaScriptEnabled = js,
            ViewportSize = new() { Width = 1100, Height = 1000 },
        });
        var page = await context.NewPageAsync();
        var external = new List<string>();
        page.RequestFinished += (_, r) => { if (!r.Url.StartsWith("file:", StringComparison.Ordinal)) external.Add($"{r.Url} → loaded"); };
        page.RequestFailed += (_, r) => { if (!r.Url.StartsWith("file:", StringComparison.Ordinal)) external.Add($"{r.Url} → failed ({r.Failure})"); };

        await page.GotoAsync(new Uri(Path.Combine(dir, file)).AbsoluteUri);
        if (js)
        {
            await page.WaitForSelectorAsync("html[data-probe-done]", new() { State = WaitForSelectorState.Attached, Timeout = 10000 });
        }
        else
        {
            await page.WaitForTimeoutAsync(1500);
        }

        md.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {file} — {mode}").AppendLine();
        md.AppendLine("| Cell | Shown |").AppendLine("|---|---|");
        foreach (var id in cells)
        {
            var text = (await page.Locator($"#{id}").InnerTextAsync()).Replace('\n', ' ').Trim();
            md.AppendLine(CultureInfo.InvariantCulture, $"| `{id}` | {text.Replace("|", "\\|", StringComparison.Ordinal)} |");
        }

        var checks = new List<(string Name, string Result)>();
        async Task Check(string name, Func<Task<string>> probe)
        {
            try { checks.Add((name, await probe())); }
            catch (PlaywrightException e) { checks.Add((name, "ERROR " + e.Message.Split('\n')[0])); }
        }

        var items = page.Locator("#items > li:visible");
        await Check("filters: visible rows (expect 4 → 6 → 4)", async () =>
        {
            var a = await items.CountAsync();
            await page.Locator("#f-delete").CheckAsync();
            var b = await items.CountAsync();
            await page.Locator("#f-create").UncheckAsync();
            var c = await items.CountAsync();
            await page.Locator("#f-create").CheckAsync();
            await page.Locator("#f-delete").UncheckAsync();
            return $"{a} → {b} → {c} {(a == 4 && b == 6 && c == 4 ? "PASS" : "FAIL")}";
        });
        // A CSS counter's value is not in the DOM or the accessibility tree: screenshot it.
        await Check("counter: screenshots of the dashed slot (expect 4, then 6)", async () =>
        {
            var stem = Path.Combine(dir, $"counter-{Path.GetFileNameWithoutExtension(file)}-{(js ? "js" : "nojs")}");
            await page.Locator("#s2 > p").First.ScreenshotAsync(new() { Path = stem + "-a.png" });
            await page.Locator("#f-delete").CheckAsync();
            await page.Locator("#s2 > p").First.ScreenshotAsync(new() { Path = stem + "-b.png" });
            await page.Locator("#f-delete").UncheckAsync();
            return $"see {Path.GetFileName(stem)}-a.png / -b.png";
        });
        await Check("anchor: counter drawn inside the dashed slot", async () =>
        {
            var slot = await page.Locator(".cnt-slot").BoundingBoxAsync();
            var count = await page.Locator("#count").BoundingBoxAsync();
            var ok = slot is not null && count is not null && Math.Abs(slot.Y - count.Y) < 3 && Math.Abs(slot.X - count.X) < 3;
            return $"slot ({slot?.X:0},{slot?.Y:0}) counter ({count?.X:0},{count?.Y:0}) {(ok ? "PASS" : "FAIL")}";
        });
        await Check("popover: click opens it under the button", async () =>
        {
            await page.Locator("#pop-btn").ClickAsync();
            var visible = await page.Locator("#pop1").IsVisibleAsync();
            var btn = await page.Locator("#pop-btn").BoundingBoxAsync();
            var pop = await page.Locator("#pop1").BoundingBoxAsync();
            var anchored = btn is not null && pop is not null && Math.Abs(pop.Y - (btn.Y + btn.Height)) < 3 && Math.Abs(pop.X - btn.X) < 3;
            await page.Keyboard.PressAsync("Escape");
            return $"visible={visible} anchored={anchored} {(visible && anchored ? "PASS" : "FAIL")}";
        });
        await Check("interestfor: hover opens the hint popover", async () =>
        {
            await page.Locator("#hint-btn").HoverAsync();
            await page.WaitForTimeoutAsync(1200);
            var visible = await page.Locator("#pop2").IsVisibleAsync();
            await page.Mouse.MoveAsync(5, 5);
            return visible ? "PASS" : "FAIL (not shown after 1.2 s hover)";
        });
        await Check("dialog: commandfor show-modal / close", async () =>
        {
            await page.Locator("#dlg-open").ClickAsync();
            var open = await page.Locator("#dlg1").IsVisibleAsync();
            if (open) await page.Locator("#dlg-close").ClickAsync();
            var closed = !await page.Locator("#dlg1").IsVisibleAsync();
            return $"opened={open} closed={closed} {(open && closed ? "PASS" : "FAIL")}";
        });
        await Check("::details-content: closed details shows content", async () =>
        {
            var box = await page.Locator(".forced p").BoundingBoxAsync();
            return box is { Height: > 0 } ? "PASS" : "FAIL";
        });
        await Check("expand all: 0 → 3 open", async () =>
        {
            var before = await page.Locator(".acc p:visible").CountAsync();
            await page.Locator("#x-all").CheckAsync();
            await page.WaitForTimeoutAsync(500);
            var after = await page.Locator(".acc p:visible").CountAsync();
            await page.Locator("#x-all").UncheckAsync();
            return $"{before} → {after} {(before == 0 && after == 3 ? "PASS" : "FAIL")}";
        });
        await Check("details name: exclusive group", async () =>
        {
            await page.Locator("#ex1 > summary").ClickAsync();
            await page.Locator("#ex2 > summary").ClickAsync();
            var ex1 = await page.Locator("#ex1").GetAttributeAsync("open");
            var ex2 = await page.Locator("#ex2").GetAttributeAsync("open");
            return ex1 is null && ex2 is not null ? "PASS" : $"FAIL (ex1 open={ex1 is not null}, ex2 open={ex2 is not null})";
        });
        await Check("end marker visible", async () => await page.Locator("#end").IsVisibleAsync() ? "PASS" : "FAIL");
        if (js)
        {
            await Check("diagnostics", async () => "<br>" + (await page.Locator("#diag").InnerTextAsync()).Replace("\n", "<br>", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal));
        }

        await Check("external requests seen by the browser", () => Task.FromResult(external.Count == 0 ? "none" : string.Join("; ", external.Distinct())));

        md.AppendLine().AppendLine("| Behaviour | Result |").AppendLine("|---|---|");
        foreach (var (name, result) in checks)
        {
            md.AppendLine(CultureInfo.InvariantCulture, $"| {name} | {result} |");
        }

        if (!file.Contains("mb", StringComparison.Ordinal))
        {
            var shot = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(file)}-{(js ? "js" : "nojs")}.png");
            await page.ScreenshotAsync(new() { Path = shot, FullPage = true });
        }
    }
}

var outFile = Path.Combine(dir, "local-results.md");
await File.WriteAllTextAsync(outFile, md.ToString());
Console.WriteLine(md.ToString());
Console.WriteLine($"Wrote {outFile}");
