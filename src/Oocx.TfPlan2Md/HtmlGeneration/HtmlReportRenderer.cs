using Oocx.TfPlan2Md.HtmlGeneration.Assets;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Renders the self-contained HTML report: one file with its stylesheet embedded and a CSP meta tag that blocks every
/// network request (R4).
/// </summary>
/// <remarks>
/// For now the report is the document frame with the title only. alpha.1 adds the sections, rendered from the
/// format-neutral review model once it has moved to <c>Reporting</c>.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.7 steps 1 and 2).
/// </remarks>
internal sealed class HtmlReportRenderer
{
    /// <summary>The title used when the run sets none, the same as the markdown report's.</summary>
    internal const string DefaultTitle = "Terraform Plan Report";

    /// <summary>
    /// Renders the report document.
    /// </summary>
    /// <param name="reportTitle">The title from <c>--report-title</c>, or <c>null</c> for <see cref="DefaultTitle"/>.</param>
    /// <returns>The complete HTML document.</returns>
    internal string Render(string? reportTitle)
    {
        var title = reportTitle ?? DefaultTitle;
        var html = new HtmlWriter().Doctype();
        html.Start("html").Attribute("lang", "en");
        html.Start("head");
        html.Void("meta").Attribute("charset", "utf-8");
        html.Void("meta").Attribute("http-equiv", "Content-Security-Policy").Attribute("content", ReportAssets.ContentSecurityPolicy);
        html.Void("meta").Attribute("name", "viewport").Attribute("content", "width=device-width, initial-scale=1");
        html.Start("title").Text(title).End();
        ReportAssets.WriteStylesheet(html);
        html.End();
        html.Start("body");
        html.Start("main").Start("h1").Text(title).End().End();
        html.End();
        html.End();
        return html.Finish();
    }
}
