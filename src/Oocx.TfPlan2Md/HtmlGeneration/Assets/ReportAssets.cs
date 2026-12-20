namespace Oocx.TfPlan2Md.HtmlGeneration.Assets;

/// <summary>
/// The report's embedded assets and the Content Security Policy that allows exactly them.
/// </summary>
/// <remarks>
/// The stylesheet and its hash are generated at build time from <c>Assets/css/</c> (see
/// <c>HtmlStylesheetSourceGenerator</c>), and so are the script and its hash (<c>HtmlScriptSourceGenerator</c>), so the CSP
/// is a constant. The script only enhances the report (search, clipboard, keyboard); the report is complete without it (R5).
/// Related feature: docs/features/171-html-output/architecture.md (§3.4 Security, §3.5.2 Source and build).
/// </remarks>
internal static class ReportAssets
{
    /// <summary>
    /// The policy for the CSP meta tag: nothing may load or run except the embedded, hashed stylesheet and script, and
    /// data: images.
    /// </summary>
    internal const string ContentSecurityPolicy =
        "default-src 'none'; img-src data:; style-src 'sha256-" + EmbeddedStylesheet.Sha256 + "'; script-src 'sha256-" + EmbeddedScript.Sha256
        + "'; base-uri 'none'; form-action 'none'";

    /// <summary>
    /// Writes the embedded stylesheet as one <c>&lt;style&gt;</c> element whose content matches the CSP hash exactly.
    /// </summary>
    /// <param name="writer">The document writer.</param>
    internal static void WriteStylesheet(HtmlWriter writer)
        => writer.TrustedRaw("<style>" + EmbeddedStylesheet.Css + "</style>");

    /// <summary>
    /// Writes the embedded script as one <c>&lt;script&gt;</c> element whose content matches the CSP hash exactly. It
    /// comes last in the body, so the document is complete when it runs.
    /// </summary>
    /// <param name="writer">The document writer.</param>
    internal static void WriteScript(HtmlWriter writer)
        => writer.TrustedRaw("<script>" + EmbeddedScript.Js + "</script>");
}
