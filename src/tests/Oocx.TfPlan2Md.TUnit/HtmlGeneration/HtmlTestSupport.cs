using System.Net;
using System.Text.RegularExpressions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Renders plans as HTML through the production CLI pipeline and cuts the report into per-resource text, so the
/// markdown invariants (attribute completeness, no secrets) run against the HTML report too.
/// Related feature: docs/features/171-html-output/specification.md (R7, §2.4).
/// </summary>
internal static partial class HtmlTestSupport
{
    /// <summary>
    /// Renders a plan to the model and the HTML report with the CLI defaults plus <paramref name="extraArgs"/>, through
    /// the production composition, so the renderer has the same provider rules as in a real run.
    /// </summary>
    /// <param name="plan">The parsed plan.</param>
    /// <param name="mappingPath">An optional principal mapping file.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The model and the HTML document.</returns>
    internal static (ReportModel Model, string Html) Render(TerraformPlan plan, string? mappingPath, params string[] extraArgs)
    {
        var (model, renderer) = Compose(plan, mappingPath, extraArgs);
        return (model, renderer.Render(model));
    }

    /// <summary>
    /// Renders both reports of a plan from one model, as a run with <c>--output</c> and <c>--html-output</c> does.
    /// </summary>
    /// <param name="plan">The parsed plan.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The markdown report and the HTML report.</returns>
    internal static (string Markdown, string Html) RenderBoth(TerraformPlan plan, params string[] extraArgs)
    {
        var services = new CompositionRoot(CliParser.Parse([.. extraArgs, "--output", "report.md", "--html-output", "report.html", "plan.json"])).ComposeServices();
        var model = services.ModelBuilder.Build(plan);
        return (services.Renderer.Render(model), services.HtmlRenderer!.Render(model));
    }

    /// <summary>
    /// Builds the model of a plan and composes the HTML renderer as <c>--format html</c> does.
    /// </summary>
    /// <param name="plan">The parsed plan.</param>
    /// <param name="mappingPath">An optional principal mapping file.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The model and the production HTML renderer.</returns>
    internal static (ReportModel Model, HtmlReportRenderer Renderer) Compose(TerraformPlan plan, string? mappingPath, params string[] extraArgs)
    {
        var args = new List<string>(extraArgs) { "--format", "html", "--output", "report.html" };
        if (mappingPath is not null)
        {
            args.Add("--principal-mapping");
            args.Add(mappingPath);
        }

        args.Add("plan.json");
        var services = new CompositionRoot(CliParser.Parse([.. args])).ComposeServices();
        var model = services.ModelBuilder.Build(plan);
        return (model, services.HtmlRenderer ?? throw new InvalidOperationException("--format html composed no HTML renderer."));
    }

    /// <summary>
    /// Maps every <c>article.resource</c> address to the markup of its article, nested child articles included,
    /// with tags removed and entities left encoded for the completeness sweep to decode.
    /// </summary>
    /// <param name="html">The HTML document.</param>
    /// <returns>The text of each resource, by address.</returns>
    internal static Dictionary<string, string> ResourceTextByAddress(string html)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in ArticleStartRegex().Matches(html))
        {
            var end = FindArticleEnd(html, match.Index + match.Length);
            var block = html[match.Index..end];
            // An icon-only value (an NSG rule's direction) carries its value as the icon's accessible name.
            var named = IconNameRegex().Replace(block, "$1 ");
            var text = BlockTagRegex().Replace(InlineTagRegex().Replace(named, string.Empty), "\n");
            result[WebUtility.HtmlDecode(match.Groups[1].Value)] = text;
        }

        return result;
    }

    /// <summary>
    /// Returns the index just after the <c>&lt;/article&gt;</c> that closes the article opened before
    /// <paramref name="start"/>.
    /// </summary>
    private static int FindArticleEnd(string html, int start)
    {
        var depth = 1;
        var index = start;
        while (depth > 0)
        {
            var open = html.IndexOf("<article", index, StringComparison.Ordinal);
            var close = html.IndexOf("</article>", index, StringComparison.Ordinal);
            if (close < 0)
            {
                throw new InvalidOperationException("An <article> is not closed.");
            }

            if (open >= 0 && open < close)
            {
                depth++;
                index = open + "<article".Length;
            }
            else
            {
                depth--;
                index = close + "</article>".Length;
            }
        }

        return index;
    }

    [GeneratedRegex("<article class=\"resource\"[^>]*? data-address=\"([^\"]*)\"[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex ArticleStartRegex();

    [GeneratedRegex("</?(?:span|code|del|ins|small|strong|em|b|a|time|button|mark)\\b[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex InlineTagRegex();

    [GeneratedRegex("<span role=\"img\" aria-label=\"([^\"]*)\"[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex IconNameRegex();

    [GeneratedRegex("<[^>]+>", RegexOptions.None, 1000)]
    private static partial Regex BlockTagRegex();
}
