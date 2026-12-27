using Microsoft.Playwright;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.TestData;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Opens rendered HTML reports in headless Chromium for the behaviour tests (171 architecture §3.6): one browser per
/// test session, the report files written once, and a fresh browser context per test with scripts on or off.
/// </summary>
/// <remarks>
/// Every request other than the report file itself is aborted and recorded; <see cref="ReportPage.DisposeAsync"/>
/// fails the test when there was one, so no behaviour test can pass while the report reaches the network (R4). The
/// Chromium build is the one Playwright installs; the first use installs it when it is missing.
/// </remarks>
internal static class ReportBrowser
{
    /// <summary>Guards the lazy start of Playwright and the browser.</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>The report files by name, written on first use.</summary>
    private static readonly Dictionary<string, string> Reports = new(StringComparer.Ordinal);

    /// <summary>The Playwright driver, or <c>null</c> before the first use.</summary>
    private static IPlaywright? _playwright;

    /// <summary>The shared browser, or <c>null</c> before the first use.</summary>
    private static IBrowser? _browser;

    /// <summary>The report of the comprehensive demo, rendered like <c>artifacts/comprehensive-demo.html</c>.</summary>
    internal const string Demo = "demo";

    /// <summary>
    /// The width of GitHub's default view of a PR Artifact, the narrowest window that a report is made for.
    /// </summary>
    internal const int PreviewWidth = 1052;

    /// <summary>The comprehensive demo with <c>--show-unchanged-values</c>, which has unchanged rows.</summary>
    internal const string DemoWithUnchanged = "demo-unchanged";

    /// <summary>The TestData plan with firewall policy rule collection groups.</summary>
    internal const string PolicyGroups = "firewall-policy-rule-collection-group-plan.json";

    /// <summary>The TestData plan with an NSG whose rules are added, changed and removed.</summary>
    internal const string NsgRules = "nsg-rule-changes.json";

    /// <summary>The TestData plan that covers the azapi views: list tables, long paths, large values and a condition.</summary>
    internal const string AzApiViews = "Html/azapi-views-plan.json";

    /// <summary>The Azure AD view plan with <c>--show-unchanged-values</c>, which has unchanged members.</summary>
    internal const string AzureAdViewsUnchanged = "azuread-unchanged";

    /// <summary>The TestData plan with 57 changes and findings that shows the change map, previews and explanations.</summary>
    internal const string Insights = "insight-views";

    /// <summary>The TestData plan with groups of equal changes and with replacement chains.</summary>
    internal const string Groups = "Html/insight-groups-plan.json";

    /// <summary>The TestData plan with networks, Conditional Access policies and storage rules.</summary>
    internal const string ResourceViews = "Html/insight-resources-plan.json";

    /// <summary>The TestData plan with network security groups and role assignments.</summary>
    internal const string SecurityViews = "Html/insight-security-plan.json";

    /// <summary>A plan with addresses, and a mapping file for them.</summary>
    internal const string NetworkNames = "network-names";

    /// <summary>The report of <see cref="NetworkNames"/> without names.</summary>
    internal const string NetworkNamesOff = "network-names-off";

    /// <summary>The TestData plan with a traffic matrix of twelve columns, wider than its card.</summary>
    internal const string WideMatrix = "Html/insight-wide-matrix-plan.json";

    /// <summary>The TestData plan with a role assignment whose ABAC condition has a summary table.</summary>
    internal const string ConditionSummary = "issue-695-condition-plan.json";

    /// <summary>
    /// Opens a report in a new browser context.
    /// </summary>
    /// <param name="report"><see cref="Demo"/>, <see cref="DemoWithUnchanged"/> or the file name of a TestData plan.</param>
    /// <param name="scripts">Whether scripts run.</param>
    /// <param name="width">The viewport width; the navigator shows from 1,280 px.</param>
    /// <param name="fragment">The URL fragment to open, without <c>#</c>, or <c>null</c>.</param>
    /// <param name="colors">Light or dark mode.</param>
    /// <param name="cancellationToken">The test's timeout token: waits for the shared browser end when it fires.</param>
    /// <returns>The open page.</returns>
    internal static async Task<ReportPage> OpenAsync(string report, bool scripts, int width = 1100, string? fragment = null, ColorScheme colors = ColorScheme.Light, CancellationToken cancellationToken = default)
    {
        var browser = await GetBrowserAsync(cancellationToken);
        var path = await ReportPathAsync(report);
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            JavaScriptEnabled = scripts,
            ReducedMotion = ReducedMotion.Reduce,
            ColorScheme = colors,
            ViewportSize = new ViewportSize { Width = width, Height = 900 },
        });
        var page = await context.NewPageAsync();
        var result = new ReportPage(context, page);
        var fileUrl = new Uri(path).AbsoluteUri;
        await context.RouteAsync("**/*", async route =>
        {
            var url = route.Request.Url;
            if (url.StartsWith(fileUrl, StringComparison.Ordinal))
            {
                await route.ContinueAsync();
                return;
            }

            result.BlockedRequests.Add(url);
            await route.AbortAsync();
        });
        page.PageError += (_, error) => result.ScriptErrors.Add(error);
        await page.GotoAsync(fragment is null ? fileUrl : fileUrl + "#" + fragment);
        return result;
    }

    /// <summary>
    /// Starts Chromium on first use, installing it when Playwright has none.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait for another test's launch.</param>
    /// <returns>The shared browser.</returns>
    private static async Task<IBrowser> GetBrowserAsync(CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (_browser is null)
            {
                _playwright = await Playwright.CreateAsync();
                // Not an [After(TestSession)] hook: TUnit runs those when any test reaches its timeout, which closed
                // the browser under the tests still using it. Disposing the driver closes its browsers.
                AppDomain.CurrentDomain.ProcessExit += (_, _) => _playwright.Dispose();
                var options = new BrowserTypeLaunchOptions { Headless = true };
                try
                {
                    _browser = await _playwright.Chromium.LaunchAsync(options);
                }
                catch (PlaywrightException)
                {
                    // No Chromium yet (a fresh CI runner): install it once, then launch again.
                    var exitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
                    if (exitCode != 0)
                    {
                        throw new InvalidOperationException($"Playwright could not install Chromium (exit code {exitCode}).");
                    }

                    _browser = await _playwright.Chromium.LaunchAsync(options);
                }
            }

            return _browser;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Renders a report into a temporary file on first use.
    /// </summary>
    /// <param name="report">The report name.</param>
    /// <returns>The file path.</returns>
    private static async Task<string> ReportPathAsync(string report)
    {
        await Gate.WaitAsync();
        try
        {
            if (!Reports.TryGetValue(report, out var path))
            {
                var sarif = Path.Combine(DemoPaths.RepositoryRoot, "examples", "static-analysis", "*.sarif");
                string[] args = report == DemoWithUnchanged
                    ? ["--code-analysis-results", sarif, "--show-unchanged-values"]
                    : ["--code-analysis-results", sarif];
                // A report named after a TestData plan renders that plan without mappings or findings.
                var testData = report.EndsWith(".json", StringComparison.Ordinal);
                var (planPath, mapping, extraArgs) = (DemoPaths.DemoPlanPath, DemoPaths.DemoPrincipalsPath, args);
                if (testData)
                {
                    (planPath, mapping, extraArgs) = (Path.Combine("TestData", report), null, []);
                }
                else if (report == AzureAdViewsUnchanged)
                {
                    (planPath, mapping, extraArgs) = (Path.Combine("TestData", "Html", "azuread-views-plan.json"), null, ["--show-unchanged-values"]);
                }

                else if (report is NetworkNames or NetworkNamesOff)
                {
                    string[] names = report == NetworkNames ? ["--network-mapping", Path.Combine("TestData", "Html", "network-names-mapping.json")] : ["--no-network-names"];
                    (planPath, mapping, extraArgs) = (Path.Combine("TestData", "Html", "network-names-plan.json"), null, names);
                }

                else if (report == Insights)
                {
                    (planPath, mapping, extraArgs) = (InsightPlans.ShopPlanPath, null, ["--code-analysis-results", InsightPlans.ShopFindingsPath]);
                }

                var plan = new TerraformPlanParser().Parse(await File.ReadAllTextAsync(planPath));
                var (_, html) = HtmlTestSupport.Render(plan, mapping, extraArgs);
                var directory = Path.Combine(Path.GetTempPath(), "tfplan2md-html-behaviour-" + Environment.ProcessId);
                Directory.CreateDirectory(directory);
                path = Path.Combine(directory, Path.GetFileNameWithoutExtension(report) + ".html");
                await File.WriteAllTextAsync(path, html);
                Reports[report] = path;
            }

            return path;
        }
        finally
        {
            Gate.Release();
        }
    }
}

/// <summary>
/// An open report page and what it did that a test must not let pass.
/// </summary>
/// <param name="Context">The browser context.</param>
/// <param name="Page">The page.</param>
internal sealed record ReportPage(IBrowserContext Context, IPage Page) : IAsyncDisposable
{
    /// <summary>Gets the requests other than the report file, which were aborted.</summary>
    internal List<string> BlockedRequests { get; } = [];

    /// <summary>Gets the uncaught script errors.</summary>
    internal List<string> ScriptErrors { get; } = [];

    /// <summary>
    /// Closes the context, then fails when the page made a network request or a script failed.
    /// </summary>
    /// <returns>A task.</returns>
    public async ValueTask DisposeAsync()
    {
        await Context.CloseAsync();
        if (BlockedRequests.Count > 0)
        {
            throw new InvalidOperationException("The report made network requests: " + string.Join(", ", BlockedRequests));
        }

        if (ScriptErrors.Count > 0)
        {
            throw new InvalidOperationException("The report script failed: " + string.Join(" | ", ScriptErrors));
        }
    }
}
