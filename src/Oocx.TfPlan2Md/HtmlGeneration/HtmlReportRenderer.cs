using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using Oocx.TfPlan2Md.HtmlGeneration.Sections;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Renders the self-contained HTML report: one file with its stylesheet embedded and a CSP meta tag that blocks every
/// network request (R4), complete without JavaScript (R5).
/// </summary>
/// <remarks>
/// alpha.1 (§3.7 step 2) renders the static report from the masked <see cref="ReportModel"/>: the header with the
/// verdict, the summary, the module navigator, every resource in the generic view, outputs, drift, findings, the plan
/// context sections and the debug section. Provider HTML views (§3.7 step 4) write their parts into the generic card.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.4, §3.7 step 2).
/// </remarks>
internal sealed class HtmlReportRenderer
{
    /// <summary>The title used when the run sets none, the same as the markdown report's.</summary>
    internal const string DefaultTitle = "Terraform Plan Report";

    /// <summary>The provider HTML views, by resource type.</summary>
    private readonly IReadOnlyDictionary<string, Views.IHtmlResourceView> _views;

    /// <summary>The formatter of icons, Azure resource IDs and resolved names, or <c>null</c>.</summary>
    private readonly IValueDisplayFormatter? _valueFormatter;

    /// <summary>The switchable views of the report.</summary>
    private readonly HtmlInsights _insights;

    /// <summary>
    /// Initializes a new instance of the <see cref="HtmlReportRenderer"/> class.
    /// </summary>
    /// <param name="valueFormatter">The formatter of icons, Azure resource IDs and resolved names, or <c>null</c> to show values as they are.</param>
    /// <param name="views">The provider HTML views; <c>null</c> for none.</param>
    /// <param name="insights">The switchable views; <c>null</c> for the default, all on without provider knowledge.</param>
    internal HtmlReportRenderer(
        IValueDisplayFormatter? valueFormatter = null,
        IEnumerable<Views.IHtmlResourceView>? views = null,
        HtmlInsights? insights = null)
    {
        _views = (views ?? []).ToDictionary(view => view.ResourceType, StringComparer.OrdinalIgnoreCase);
        _valueFormatter = valueFormatter;
        _insights = insights ?? HtmlInsights.Default;
    }

    /// <summary>
    /// Renders the report document.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="diagnostics">The <c>--debug</c> diagnostics, or <c>null</c> when the run has none.</param>
    /// <returns>The complete HTML document.</returns>
    internal string Render(ReportModel model, DiagnosticReport? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(model);

        var title = string.IsNullOrWhiteSpace(model.ReportTitle) ? DefaultTitle : model.ReportTitle;
        var html = new HtmlWriter().Doctype();
        html.Start("html").Attribute("lang", "en");
        WriteHead(html, title);
        html.Start("body");

        ReportBody.Write(new HtmlReportContext(html, model, new HtmlValues(_valueFormatter, model.NetworkNames), _views, _insights), title, diagnostics);
        ReportAssets.WriteScript(html);

        html.End();
        html.End();
        return html.Finish();
    }

    /// <summary>
    /// Writes the document head: charset, the CSP, the viewport, the title and the embedded stylesheet.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="title">The report title.</param>
    private static void WriteHead(HtmlWriter html, string title)
    {
        html.Start("head");
        html.Void("meta").Attribute("charset", "utf-8");
        html.Void("meta").Attribute("http-equiv", "Content-Security-Policy").Attribute("content", ReportAssets.ContentSecurityPolicy);
        html.Void("meta").Attribute("name", "viewport").Attribute("content", "width=device-width, initial-scale=1");
        html.Void("meta").Attribute("name", "color-scheme").Attribute("content", "light dark");
        html.Start("title").Text(title).End();
        ReportAssets.WriteStylesheet(html);
        html.End();
    }
}
